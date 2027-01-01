using FluentValidation.Results;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Producao.Aplicacao;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Dominio;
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

        rotas.MapPatch("/api/v1/pedidos/{id:guid}/entrega-prevista", Remarcar)
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Produção")
            .WithName("RemarcarEntrega")
            .WithSummary("Remarca a entrega prevista de um pedido da fila, move o vencimento do saldo e avisa o cliente. Exige a versão atual.")
            .Produces<PedidoNaFilaResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        rotas.MapPost("/api/v1/pedidos/{id:guid}/ficha", Ficha)
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Produção")
            .WithName("FichaDeProducao")
            .WithSummary("PDF da ficha de produção, gerado na hora e não guardado (RN89). Só com o sinal pago em diante.")
            .Produces<Stream>(StatusCodes.Status200OK, "application/pdf")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    /// <summary>
    /// "Fechado" para a ficha é o sinal pago em diante, como na fila (RN141): antes dele a peça não pode ser produzida.
    /// Entregue continua valendo, para reimprimir ou refazer.
    /// </summary>
    private static readonly StatusPedido[] ComFicha = [.. Pedido.NaFila, StatusPedido.Entregue];

    /// <summary>O mesmo teto do prazo de produção no aceite (10 anos).</summary>
    private const int PrazoMaximoDias = 3650;

    private static async Task<IResult> Ficha(Guid id, MaunzDbContext banco, Armazenamento armazenamento, HttpContext http,
        ILogger<ProducaoRotas> log, CancellationToken ct)
    {
        var pedido = await banco.Pedidos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (pedido is null) return PedidoRotas.NaoEncontrado();
        if (!ComFicha.Contains(pedido.Status)) return PedidoFluxoRotas.Recusado("A ficha sai depois do sinal pago.");

        var versao = await banco.PedidoVersoes.AsNoTracking().Include(v => v.Itens).ThenInclude(i => i.Opcoes).AsSplitQuery()
            .SingleAsync(v => v.Id == pedido.VersaoVigenteId, ct);
        var personalizacoes = versao.Itens.ToDictionary(i => i.Id, i => PersonalizacaoGravada.Ler(i.Personalizacao));
        var modelos = versao.Itens.Select(i => i.ModeloId).Distinct().ToList();
        var partes = await banco.Partes.AsNoTracking().Where(p => modelos.Contains(p.ModeloId))
            .ToDictionaryAsync(p => (p.ModeloId, p.Codigo), p => p.Nome, ct);
        var idsDasFontes = personalizacoes.Values.SelectMany(p => p.Itens ?? [])
            .Select(t => Guid.TryParse(t.Fonte, out var fonte) ? fonte : Guid.Empty).Distinct().ToList();
        var fontes = await banco.Fontes.AsNoTracking().Where(f => idsDasFontes.Contains(f.Id))
            .ToDictionaryAsync(f => f.Id.ToString(), f => f.Nome, StringComparer.OrdinalIgnoreCase, ct);
        var idsDasFotos = personalizacoes.Values.SelectMany(p => p.ArquivoIds()).Distinct().ToList();
        var guardadas = await banco.Arquivos.AsNoTracking().Where(a => idsDasFotos.Contains(a.Id) && a.ExcluidoEm == null)
            .Select(a => new { a.Id, a.Chave }).ToListAsync(ct);

        var fotos = new Dictionary<Guid, byte[]>();
        try
        {
            foreach (var foto in guardadas)
            {
                // Registrada e sem objeto (cópia restaurada, por exemplo): sai como a apagada, com aviso.
                using var objeto = await armazenamento.AbrirAsync(foto.Chave, ct);
                if (objeto is not null) fotos[foto.Id] = await FichaDeProducao.MiniaturaAsync(objeto.ResponseStream, ct);
            }
        }
        catch (Exception erro) when (!ct.IsCancellationRequested)
        {
            log.LogError(erro, "Não foi possível ler as fotos da ficha do pedido {Pedido}.", id);
            http.Response.Headers.RetryAfter = "5";
            return Results.Problem(title: "Não foi possível ler as fotos agora. Tente de novo em instantes.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        var pdf = FichaDeProducao.Gerar(new(pedido.Numero, versao.Numero, [.. versao.Itens.OrderBy(i => i.Sequencia)], partes, fontes, fotos));
        return Results.File(pdf, "application/pdf", $"ficha-pedido-{pedido.Numero}-v{versao.Numero}.pdf");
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
        var consulta = Consulta(banco, situacoes);

        var (numero, porPagina) = Respostas.Limites(pagina, tamanho);
        var total = await consulta.CountAsync(ct);
        var linhas = await LerAsync(banco, relogio, consulta
            .OrderByDescending(p => p.Prioridade).ThenBy(p => p.EntregaPrevista).ThenBy(p => p.Numero)
            .Skip((numero - 1) * porPagina).Take(porPagina), ct);
        return Results.Ok(new ListaPaginada<PedidoNaFilaResposta>(linhas, total, numero, porPagina));
    }

    /// <summary>Os pedidos da fila nas situações dadas (também usada no painel).</summary>
    internal static IQueryable<Pedido> Consulta(MaunzDbContext banco, StatusPedido[] situacoes) =>
        banco.Pedidos.AsNoTracking().Where(p => situacoes.Contains(p.Status));

    internal static bool Atrasado(DateOnly? entrega, DateOnly hoje) => entrega < hoje;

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

    private static async Task<IResult> Remarcar(Guid id, EntregaPrevistaEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        var agora = relogio.GetUtcNow();
        var hoje = (await banco.Papelarias.AsNoTracking().SingleAsync(ct)).Hoje(agora);
        if (corpo.Data is not { } data) validacao.Errors.Add(new("data", "Informe a nova data."));
        else if (data < hoje) validacao.Errors.Add(new("data", "A data não pode ficar no passado."));
        else if (data > hoje.AddDays(PrazoMaximoDias)) validacao.Errors.Add(new("data", "A data está longe demais."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await PedidoFluxoRotas.TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        if (pedido.Versao != versao!.Value)
            return PedidoFluxoRotas.Recusado("O pedido mudou desde que você o abriu. Veja a versão atual e tente de novo.");
        if (!Pedido.NaFila.Contains(pedido.Status)) return PedidoFluxoRotas.Recusado("A entrega só se remarca com o sinal pago e antes de o pedido ser entregue.");

        // A mesma data não muda nada nem avisa de novo.
        if (pedido.EntregaPrevista != corpo.Data)
        {
            pedido.Remarcar(corpo.Data!.Value, usuario.Id, agora);
            var saldo = await banco.ContasReceber
                .SingleOrDefaultAsync(c => c.PedidoId == id && c.Tipo == TipoCobranca.Saldo && c.CanceladaEm == null, ct);
            saldo?.Cobrar(saldo.Valor, corpo.Data, usuario.Id, agora);
            await PedidoFluxoRotas.AvisarClienteAsync(banco, pedido, "entrega_remarcada", agora, ct);
            await banco.SaveChangesAsync(ct);
        }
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
            PedidoRotas.Texto(l.Pedido.Status), l.Pedido.Prioridade, l.Pedido.EntregaPrevista, Atrasado(l.Pedido.EntregaPrevista, hoje), l.Pedido.Versao))];
    }
}
