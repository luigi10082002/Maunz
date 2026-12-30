using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Microsoft.EntityFrameworkCore;
using static Maunz.Api.Modulos.Pedidos.Entrega.PedidoFluxoRotas;

namespace Maunz.Api.Modulos.Receber.Entrega;

/// <summary>Versão e texto das regras de cancelamento em vigor, e o aceite guardado no pedido.</summary>
public sealed record TermosResposta(short Versao, string Texto, DateTimeOffset? AceitoEm, short? VersaoAceita);

/// <summary>A versão é a que a pessoa leu.</summary>
public sealed record AceiteDosTermosEntrada(short? Versao);

/// <summary>Regras de cancelamento do pedido (RN63): o cliente aceita; sem conta, o papeleiro registra.</summary>
public sealed class TermosRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/pedidos/{id:guid}/termos")
            .WithTags("Contas a receber")
            .RequireAuthorization("cliente_ou_papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .AddEndpointFilter<DonoDoPedidoFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapGet("/", Obter)
            .WithName("TermosDoPedido")
            .WithSummary("As regras de cancelamento e o aceite deste pedido.")
            .Produces<TermosResposta>();

        grupo.MapPost("/aceite", Aceitar)
            .WithName("AceitarTermos")
            .WithSummary("Registra o aceite da versão lida. O papeleiro só registra por cliente sem conta.")
            .Produces<TermosResposta>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, CancellationToken ct) =>
        await banco.Pedidos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct) is { } pedido
            ? await RespostaAsync(banco, pedido, ct)
            : PedidoRotas.NaoEncontrado();

    private static async Task<IResult> Aceitar(Guid id, AceiteDosTermosEntrada corpo, MaunzDbContext banco, UsuarioAtual usuario,
        TimeProvider relogio, CancellationToken ct)
    {
        if (corpo.Versao is null) return Campo("versao", "Informe a versão das regras que foi lida.");

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        var atual = await banco.Papelarias.Select(p => p.VersaoTermos).SingleAsync(ct);
        if (corpo.Versao != atual) return Recusado("As regras mudaram. Leia a versão atual.");
        if (pedido.Status == StatusPedido.Cancelado) return Recusado("O pedido está cancelado.");
        // Repetido, ou com o sinal já pago: o aceite que valeu não é reescrito.
        var antesDoSinal = pedido.Status is StatusPedido.Rascunho or StatusPedido.Enviado or StatusPedido.AguardandoSinal;
        if (pedido.TermosAceitosEm is not null && (pedido.TermosVersao == atual || !antesDoSinal)) return await RespostaAsync(banco, pedido, ct);

        if (usuario.Papeleiro && pedido.ClienteId != usuario.ClienteId
            && await banco.Clientes.IgnoreQueryFilters().AnyAsync(c => c.Id == pedido.ClienteId && c.UsuarioId != null, ct))
            return Recusado("O cliente tem conta: é ele quem aceita as regras.");

        pedido.AceitarTermos(atual, usuario.Id, relogio.GetUtcNow());
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return await RespostaAsync(banco, pedido, ct);
    }

    private static async Task<IResult> RespostaAsync(MaunzDbContext banco, Pedido pedido, CancellationToken ct)
    {
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        return Results.Ok(new TermosResposta(papelaria.VersaoTermos, papelaria.TextoTermos, pedido.TermosAceitosEm, pedido.TermosVersao));
    }
}
