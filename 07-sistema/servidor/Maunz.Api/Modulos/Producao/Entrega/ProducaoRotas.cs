using FluentValidation.Results;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Producao.Entrega;

/// <summary>Fila de produção: pedidos com o sinal pago até a entrega, por prioridade e entrega prevista (RN88).</summary>
public sealed class ProducaoRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/api/v1/producao", Fila)
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Produção")
            .WithName("FilaDeProducao")
            .WithSummary("Pedidos em sinal_pago, em_producao e pronto, por prioridade e entrega prevista (status filtra um deles; tamanho até 100).")
            .Produces<ListaPaginada<PedidoNaFilaResposta>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        rotas.MapPatch("/api/v1/pedidos/{id:guid}/prioridade", Priorizar)
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Produção")
            .WithName("PriorizarPedido")
            .WithSummary("Muda a prioridade (0 a 9) de um pedido da fila. Exige a versão atual (If-Match ou campo versao).")
            .Produces<PedidoNaFilaResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> Fila(MaunzDbContext banco, TimeProvider relogio, CancellationToken ct, string? status = null,
        int? pagina = null, int? tamanho = null)
    {
        var situacoes = Pedido.NaFila;
        if (Normalizacao.TextoOuNulo(status) is { } texto)
        {
            situacoes = [.. Pedido.NaFila.Where(s => PedidoRotas.Texto(s) == texto)];
            if (situacoes.Length == 0) return PedidoFluxoRotas.Campo("status", "Use sinal_pago, em_producao ou pronto.");
        }
        var consulta = banco.Pedidos.AsNoTracking().Where(p => situacoes.Contains(p.Status));

        var (numero, porPagina) = Respostas.Limites(pagina, tamanho);
        var total = await consulta.CountAsync(ct);
        var linhas = await LerAsync(banco, relogio, consulta
            .OrderByDescending(p => p.Prioridade).ThenBy(p => p.EntregaPrevista).ThenBy(p => p.Numero)
            .Skip((numero - 1) * porPagina).Take(porPagina), ct);
        return Results.Ok(new ListaPaginada<PedidoNaFilaResposta>(linhas, total, numero, porPagina));
    }

    private static async Task<IResult> Priorizar(Guid id, PrioridadeEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (corpo.Prioridade is not (>= 0 and <= Pedido.PrioridadeMaxima))
            validacao.Errors.Add(new("prioridade", $"A prioridade vai de 0 a {Pedido.PrioridadeMaxima}."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await PedidoFluxoRotas.TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();
        if (!Pedido.NaFila.Contains(pedido.Status)) return PedidoFluxoRotas.Recusado("O pedido não está na fila de produção.");

        pedido.Priorizar((short)corpo.Prioridade!.Value, usuario.Id, relogio.GetUtcNow());
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Ok((await LerAsync(banco, relogio, banco.Pedidos.AsNoTracking().Where(p => p.Id == id), ct)).Single());
    }

    private static async Task<List<PedidoNaFilaResposta>> LerAsync(MaunzDbContext banco, TimeProvider relogio, IQueryable<Pedido> pedidos,
        CancellationToken ct)
    {
        var hoje = (await banco.Papelarias.AsNoTracking().SingleAsync(ct)).Hoje(relogio.GetUtcNow());
        // O nome continua aparecendo mesmo que o cliente tenha sido excluído depois.
        var linhas = await pedidos
            .Select(p => new
            {
                Pedido = p,
                Cliente = banco.Clientes.IgnoreQueryFilters().Where(c => c.Id == p.ClienteId).Select(c => c.Nome).First(),
            })
            .ToListAsync(ct);
        return [.. linhas.Select(l => new PedidoNaFilaResposta(l.Pedido.Id, l.Pedido.Numero, l.Pedido.ClienteId, l.Cliente,
            PedidoRotas.Texto(l.Pedido.Status), l.Pedido.Prioridade, l.Pedido.EntregaPrevista, l.Pedido.EntregaPrevista < hoje, l.Pedido.Versao))];
    }
}
