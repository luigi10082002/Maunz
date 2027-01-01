using System.Data;
using System.Linq.Expressions;
using System.Security.Claims;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Estoque.Entrega;
using Maunz.Api.Modulos.Pagar.Entrega;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Producao.Entrega;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Relatorios.Entrega;

public sealed record PedidosNaSituacaoResposta(string Situacao, int Quantidade);

public sealed record PedidosDoPainelResposta(IReadOnlyList<PedidosNaSituacaoResposta> PorSituacao, int AAvaliar, int SolicitacoesAbertas);

/// <summary>Da fila de produção: atrasadas e as que vencem de hoje até <c>dias</c> à frente.</summary>
public sealed record EntregasDoPainelResposta(int Atrasadas, int Proximas, int Dias);

/// <summary>O que está em aberto; as vencidas estão contidas no total.</summary>
public sealed record EmAbertoDoPainelResposta(int Quantidade, decimal Valor, int Vencidas, decimal ValorVencido);

/// <summary>
/// Do mês corrente no fuso da papelaria, pelo total vigente e sem cancelados: vendas pelo dia de fechamento, `fechado_em` (RN68)
/// e entregues pelo dia da entrega.
/// </summary>
public sealed record VendasDoPainelResposta(DateOnly Mes, int Quantidade, decimal Total, int Entregues, decimal TotalEntregue);

/// <summary>Cada bloco vem nulo para quem não o vê (RN94).</summary>
public sealed record PainelResposta(DateOnly Hoje, PedidosDoPainelResposta? Pedidos, EntregasDoPainelResposta? Entregas,
    EmAbertoDoPainelResposta? AReceber, EmAbertoDoPainelResposta? APagar, int? EstoqueBaixo, VendasDoPainelResposta? Vendas);

/// <summary>
/// Painel (RF69, UC24), só leitura. Cada número usa a mesma consulta da tela do módulo, para não divergir.
/// Um papel vê um bloco só se já pode abrir a tela dele (RN94).
/// </summary>
public sealed class PainelRotas : IRotas
{
    private const int DiasProximos = 7;

    public void Mapear(IEndpointRouteBuilder rotas) =>
        rotas.MapGet("/api/v1/painel", Obter)
            .RequireAuthorization("equipe_do_painel")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Relatórios")
            .WithName("ObterPainel")
            .WithSummary("Pendências e números do mês. Papeleiro vê tudo; financeiro, a receber, a pagar e vendas; estoque, o estoque baixo.")
            .Produces<PainelResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

    /// <summary>Os pedidos por trás de um número do painel, para a lista de pedidos; nulo se o recorte não existe.</summary>
    internal static async Task<IQueryable<Guid>?> PedidosDoRecorteAsync(MaunzDbContext banco, TimeProvider relogio, string recorte,
        CancellationToken ct)
    {
        if (recorte == "com_solicitacao") return PedidoSolicitacaoRotas.Abertas(banco).Select(s => s.PedidoId);
        if (recorte is not ("vendidos_no_mes" or "entregues_no_mes")) return null;
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        var (inicio, fim) = MesCorrente(papelaria, papelaria.Hoje(relogio.GetUtcNow()));
        Expression<Func<Pedido, bool>> quando = recorte == "vendidos_no_mes"
            ? p => p.FechadoEm >= inicio && p.FechadoEm < fim
            : p => p.EntregueEm >= inicio && p.EntregueEm < fim;
        return VendasRotas.Vigentes(banco, quando).Select(v => v.PedidoId);
    }

    private static (DateTimeOffset Inicio, DateTimeOffset Fim) MesCorrente(Papelaria papelaria, DateOnly hoje)
    {
        var mes = new DateOnly(hoje.Year, hoje.Month, 1);
        return VendasRotas.Intervalo(mes, mes.AddMonths(1).AddDays(-1), papelaria.Fuso);
    }

    private static async Task<IResult> Obter(MaunzDbContext banco, TimeProvider relogio, ClaimsPrincipal pessoa, CancellationToken ct)
    {
        bool Tem(PapelAcesso papel) => pessoa.IsInRole(papel.Nome());
        var papeleiro = Tem(PapelAcesso.Papeleiro);
        var dinheiro = papeleiro || Tem(PapelAcesso.Financeiro);
        var estoque = papeleiro || Tem(PapelAcesso.Estoque);

        // Todos os blocos têm de ver o mesmo banco.
        await using var transacao = await banco.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        var hoje = papelaria.Hoje(relogio.GetUtcNow());
        return Results.Ok(new PainelResposta(hoje,
            papeleiro ? await PedidosAsync(banco, ct) : null,
            papeleiro ? await EntregasAsync(banco, hoje, ct) : null,
            dinheiro ? await AReceberAsync(banco, hoje, ct) : null,
            dinheiro ? await APagarAsync(banco, hoje, ct) : null,
            estoque ? await EstoqueRotas.Baixos(banco).CountAsync(ct) : null,
            dinheiro ? await VendasAsync(banco, papelaria, hoje, ct) : null));
    }

    private static async Task<PedidosDoPainelResposta> PedidosAsync(MaunzDbContext banco, CancellationToken ct)
    {
        var contagem = await banco.Pedidos.GroupBy(p => p.Status).Select(g => new { g.Key, Quantidade = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Quantidade, ct);
        return new([.. Enum.GetValues<StatusPedido>().Select(s => new PedidosNaSituacaoResposta(PedidoRotas.Texto(s), contagem.GetValueOrDefault(s)))],
            contagem.GetValueOrDefault(StatusPedido.Enviado),
            await PedidoSolicitacaoRotas.Abertas(banco).CountAsync(ct));
    }

    private static async Task<EntregasDoPainelResposta> EntregasAsync(MaunzDbContext banco, DateOnly hoje, CancellationToken ct)
    {
        var datas = await ProducaoRotas.Consulta(banco, Pedido.NaFila).Select(p => p.EntregaPrevista).ToListAsync(ct);
        var limite = hoje.AddDays(DiasProximos);
        return new(datas.Count(d => ProducaoRotas.Atrasado(d, hoje)), datas.Count(d => d >= hoje && d <= limite), DiasProximos);
    }

    private static async Task<EmAbertoDoPainelResposta> AReceberAsync(MaunzDbContext banco, DateOnly hoje, CancellationToken ct)
    {
        var linhas = await CobrancaListaRotas.EmAberto(CobrancaListaRotas.Consulta(banco)).ToListAsync(ct);
        return Somar(linhas.Select(l => (CobrancaListaRotas.Falta(l), l.Conta.Vencimento)), hoje);
    }

    private static async Task<EmAbertoDoPainelResposta> APagarAsync(MaunzDbContext banco, DateOnly hoje, CancellationToken ct)
    {
        var linhas = await ContaPagarRotas.EmAberto(ContaPagarRotas.ComPago(banco, banco.ContasPagar.AsNoTracking()))
            .Select(x => new { Falta = x.Conta.Valor - x.Pago, x.Conta.Vencimento })
            .ToListAsync(ct);
        return Somar(linhas.Select(l => (l.Falta, (DateOnly?)l.Vencimento)), hoje);
    }

    private static EmAbertoDoPainelResposta Somar(IEnumerable<(decimal Falta, DateOnly? Vencimento)> abertas, DateOnly hoje)
    {
        var todas = abertas.ToList();
        var vencidas = todas.Where(a => a.Vencimento < hoje).ToList();
        return new(todas.Count, todas.Sum(a => a.Falta), vencidas.Count, vencidas.Sum(a => a.Falta));
    }

    private static async Task<VendasDoPainelResposta> VendasAsync(MaunzDbContext banco, Papelaria papelaria, DateOnly hoje, CancellationToken ct)
    {
        var (inicio, fim) = MesCorrente(papelaria, hoje);

        async Task<(int, decimal)> TotaisAsync(Expression<Func<Pedido, bool>> quando)
        {
            var totais = await VendasRotas.Vigentes(banco, quando)
                .GroupBy(v => 1)
                .Select(g => new { Quantidade = g.Count(), Total = g.Sum(v => v.Total) })
                .SingleOrDefaultAsync(ct);
            return (totais?.Quantidade ?? 0, totais?.Total ?? 0m);
        }

        var (quantidade, total) = await TotaisAsync(p => p.FechadoEm >= inicio && p.FechadoEm < fim);
        var (entregues, totalEntregue) = await TotaisAsync(p => p.EntregueEm >= inicio && p.EntregueEm < fim);
        return new(new DateOnly(hoje.Year, hoje.Month, 1), quantidade, total, entregues, totalEntregue);
    }
}
