using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Relatorios.Entrega;

/// <summary><c>NoPrazo</c> é nulo enquanto o pedido não foi entregue ou quando não há data prometida.</summary>
public sealed record LinhaDePedidoResposta(Guid PedidoId, int Numero, string Situacao, DateOnly CriadoEm, decimal? Total, int Alteracoes,
    DateOnly? DataPrometida, DateOnly? EntregueEm, bool? NoPrazo);

/// <summary>A média é por pedido aceito e o percentual é sobre os entregues com data; nulos sem base para a conta.</summary>
public sealed record PedidosDoPeriodoResposta(DateOnly De, DateOnly Ate, string? Situacao, int Quantidade, decimal? MediaDeAlteracoes,
    decimal? PercentualNoPrazo, IReadOnlyList<LinhaDePedidoResposta> Linhas);

/// <summary>
/// Pedidos que entraram no período (dia da criação no fuso da papelaria), em qualquer situação, só leitura. Alteração é a solicitação de
/// alteração, que só existe depois do aceite (15.2), com qualquer resposta. O prazo compara o dia da entrega com a entrega prevista vigente,
/// que é a data que o cliente vê, já com o que foi remarcado com ele.
/// </summary>
public sealed class PedidosDoPeriodoRotas : IRotas
{
    /// <summary>O CSV é lido por gente: leva o rótulo, e não o código da API.</summary>
    private static readonly Dictionary<string, string> Rotulos = new()
    {
        ["rascunho"] = "Rascunho", ["enviado"] = "Enviado", ["aguardando_sinal"] = "Aguardando sinal", ["sinal_pago"] = "Sinal pago",
        ["em_producao"] = "Em produção", ["pronto"] = "Pronto", ["entregue"] = "Entregue", ["cancelado"] = "Cancelado",
    };

    public void Mapear(IEndpointRouteBuilder rotas) =>
        rotas.MapGet("/api/v1/relatorios/pedidos", Obter)
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Relatórios")
            .WithName("ConsultarPedidosDoPeriodo")
            .WithSummary($"Pedidos criados no período (de=AAAA-MM-DD&ate=AAAA-MM-DD, até {Periodo.MaximoDeDias} dias), com alterações e prazo; formato=csv baixa as linhas.")
            .Produces<PedidosDoPeriodoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> Obter(MaunzDbContext banco, CancellationToken ct, string? de = null, string? ate = null,
        string? situacao = null, string? formato = null)
    {
        if (Periodo.Ler(de, ate, formato, out var primeiro, out var ultimo) is { } invalido) return invalido;
        var situacoes = Enum.GetValues<StatusPedido>();
        var filtro = situacoes.Where(s => PedidoRotas.Texto(s) == situacao).Select(s => (StatusPedido?)s).FirstOrDefault();
        if (situacao is not null && filtro is null)
            return PedidoFluxoRotas.Campo("situacao", $"Use {string.Join(", ", situacoes.Select(PedidoRotas.Texto))}.");

        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        var (inicio, fim) = VendasRotas.Intervalo(primeiro, ultimo, papelaria.Fuso);
        var pedidos = banco.Pedidos.Where(p => p.CriadoEm >= inicio && p.CriadoEm < fim);
        if (filtro is { } status) pedidos = pedidos.Where(p => p.Status == status);

        var lidos = await pedidos.OrderBy(p => p.Numero).Select(p => new
        {
            p.Id, p.Numero, p.Status, p.CriadoEm, p.FechadoEm, p.EntregaPrevista, p.EntregueEm,
            Total = banco.PedidoVersoes.Where(v => v.Id == p.VersaoVigenteId).Select(v => (decimal?)v.Total).FirstOrDefault(),
            Alteracoes = banco.Solicitacoes.Count(s => s.PedidoId == p.Id && s.Tipo == TipoSolicitacao.Alteracao),
        }).ToListAsync(ct);

        var linhas = lidos.Select(p =>
        {
            DateOnly? entregue = p.EntregueEm is { } quando ? papelaria.Hoje(quando) : null;
            bool? noPrazo = p.Status == StatusPedido.Entregue && entregue is { } dia && p.EntregaPrevista is { } prometida ? dia <= prometida : null;
            return new LinhaDePedidoResposta(p.Id, p.Numero, PedidoRotas.Texto(p.Status), papelaria.Hoje(p.CriadoEm), p.Total, p.Alteracoes,
                p.EntregaPrevista, entregue, noPrazo);
        }).ToList();

        if (formato == "csv")
            return Csv.Arquivo("pedidos", primeiro, ultimo,
                ["Pedido", "Criado em", "Situação", "Total", "Alterações", "Data prometida", "Entregue em", "No prazo"],
                linhas.Select(l => new object?[]
                    { l.Numero, l.CriadoEm, Rotulos[l.Situacao], l.Total, l.Alteracoes, l.DataPrometida, l.EntregueEm, l.NoPrazo }));

        // O cancelado e o que não foi aceito não podiam receber alteração: ficam fora da média.
        var aceitos = lidos.Where(p => p.FechadoEm is not null && p.Status != StatusPedido.Cancelado).ToList();
        var comPrazo = linhas.Where(l => l.NoPrazo is not null).ToList();
        return Results.Ok(new PedidosDoPeriodoResposta(primeiro, ultimo, situacao, linhas.Count,
            aceitos.Count == 0 ? null : decimal.Round((decimal)aceitos.Sum(p => p.Alteracoes) / aceitos.Count, 2, MidpointRounding.AwayFromZero),
            comPrazo.Count == 0 ? null : decimal.Round(100m * comPrazo.Count(l => l.NoPrazo == true) / comPrazo.Count, 1, MidpointRounding.AwayFromZero),
            linhas));
    }
}
