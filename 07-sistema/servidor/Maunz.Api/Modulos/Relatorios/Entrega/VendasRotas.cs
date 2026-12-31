using System.Data;
using System.Globalization;
using System.Linq.Expressions;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Relatorios.Entrega;

/// <summary>
/// Um dia, uma semana, um mês ou um modelo com venda. Por tempo, <c>Periodo</c> é o primeiro dia (a semana começa na segunda, mesmo antes de
/// <c>de</c>). Por modelo, o total é o dos itens, e o ajuste de preço, que é do pedido inteiro, vem numa linha sem modelo.
/// </summary>
public sealed record LinhaDeVendasResposta(DateOnly? Periodo, Guid? ModeloId, string? Modelo, int Pedidos, int Pecas, decimal Total, decimal Custo,
    decimal Margem);

public sealed record VendasResposta(DateOnly De, DateOnly Ate, string Agrupar, int Pedidos, int Pecas, decimal Total, decimal Custo, decimal Margem,
    IReadOnlyList<LinhaDeVendasResposta> Linhas);

/// <summary>
/// Relatório de vendas, custo e margem (RF69), só leitura. A venda conta pelo dia do aceite no fuso da papelaria, sem os cancelados, pelo
/// total vigente (RN68). O custo é o consumo gravado, ao custo do aceite, e a margem não desconta mão de obra (RN93).
/// </summary>
public sealed class VendasRotas : IRotas
{
    private const int MaximoDeDias = 366;
    private const string AjusteDePreco = "Ajuste de preço";
    private static readonly string[] Agrupamentos = ["dia", "semana", "mes", "modelo"];

    private sealed record Peca(Guid ModeloId, int Quantidade, decimal Total, decimal Custo);

    private sealed record Venda(Guid PedidoId, DateOnly Dia, decimal Ajuste, decimal Total, IReadOnlyList<Peca> Pecas)
    {
        public int Quantidade => Pecas.Sum(p => p.Quantidade);
        public decimal Custo => Pecas.Sum(p => p.Custo);
    }

    public void Mapear(IEndpointRouteBuilder rotas) =>
        rotas.MapGet("/api/v1/relatorios/vendas", Obter)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Relatórios")
            .WithName("ConsultarVendas")
            .WithSummary($"Vendas, custo e margem do período (de=AAAA-MM-DD&ate=AAAA-MM-DD, até {MaximoDeDias} dias), agrupar=dia (padrão), semana, mes ou modelo.")
            .Produces<VendasResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

    /// <summary>Do começo do primeiro dia ao começo do dia seguinte ao último, no fuso da papelaria.</summary>
    internal static (DateTimeOffset Inicio, DateTimeOffset Fim) Intervalo(DateOnly primeiro, DateOnly ultimo, string fuso)
    {
        var zona = TimeZoneInfo.FindSystemTimeZoneById(fuso);
        AdminRotas.LerData($"{primeiro:yyyy-MM-dd}", zona, fimDoDia: false, out var inicio);
        AdminRotas.LerData($"{ultimo.AddDays(1):yyyy-MM-dd}", zona, fimDoDia: false, out var fim);
        return (inicio!.Value, fim!.Value);
    }

    /// <summary>A versão vigente dos pedidos não cancelados (RN68): a mesma conta para o painel e o relatório.</summary>
    internal static IQueryable<PedidoVersao> Vigentes(MaunzDbContext banco, Expression<Func<Pedido, bool>> quando) =>
        from p in banco.Pedidos.Where(p => p.Status != StatusPedido.Cancelado).Where(quando)
        join v in banco.PedidoVersoes on p.VersaoVigenteId equals (Guid?)v.Id
        select v;

    private static async Task<IResult> Obter(MaunzDbContext banco, CancellationToken ct, string? de = null, string? ate = null, string? agrupar = null)
    {
        if (LerDia(de) is not { } primeiro) return PedidoFluxoRotas.Campo("de", "Informe a data como AAAA-MM-DD.");
        if (LerDia(ate) is not { } ultimo) return PedidoFluxoRotas.Campo("ate", "Informe a data como AAAA-MM-DD.");
        if (ultimo < primeiro) return PedidoFluxoRotas.Campo("ate", "O fim é antes do começo.");
        if (ultimo.DayNumber - primeiro.DayNumber >= MaximoDeDias) return PedidoFluxoRotas.Campo("ate", $"O período passa de {MaximoDeDias} dias.");
        agrupar ??= Agrupamentos[0];
        if (!Agrupamentos.Contains(agrupar)) return PedidoFluxoRotas.Campo("agrupar", $"Use {string.Join(", ", Agrupamentos)}.");

        // Vendas, itens e consumo têm de ver o mesmo banco.
        await using var transacao = await banco.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var vendas = await LerAsync(banco, primeiro, ultimo, ct);
        var linhas = agrupar == "modelo" ? await PorModeloAsync(banco, vendas, ct) : PorTempo(vendas, agrupar);
        var (total, custo) = (vendas.Sum(v => v.Total), vendas.Sum(v => v.Custo));
        return Results.Ok(new VendasResposta(primeiro, ultimo, agrupar, vendas.Count, vendas.Sum(v => v.Quantidade), total, custo, total - custo, linhas));
    }

    private static DateOnly? LerDia(string? texto) =>
        DateOnly.TryParseExact(texto?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia)
            && dia.Year is >= 1900 and <= 9000 ? dia : null;

    private static async Task<List<Venda>> LerAsync(MaunzDbContext banco, DateOnly primeiro, DateOnly ultimo, CancellationToken ct)
    {
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        var (inicio, fim) = Intervalo(primeiro, ultimo, papelaria.Fuso);
        var vigentes = Vigentes(banco, p => p.FechadoEm >= inicio && p.FechadoEm < fim);

        var versoes = await (from v in vigentes
                             join p in banco.Pedidos on v.PedidoId equals p.Id
                             select new { v.Id, v.PedidoId, v.Ajuste, v.Total, p.FechadoEm }).ToListAsync(ct);
        var itens = await (from v in vigentes
                           join i in banco.Itens on v.Id equals i.VersaoId
                           select new { i.Id, i.VersaoId, i.ModeloId, i.Quantidade, i.PrecoUnitario }).ToListAsync(ct);
        var custos = await (from v in vigentes
                            join i in banco.Itens on v.Id equals i.VersaoId
                            join c in banco.ItemConsumos on i.Id equals c.ItemId
                            group c by c.ItemId into g
                            select new { g.Key, Custo = g.Sum(c => c.Quantidade * c.CustoUnitario) }).ToDictionaryAsync(g => g.Key, g => g.Custo, ct);

        // O custo arredonda por item, para qualquer agrupamento somar o mesmo.
        var pecas = itens.ToLookup(i => i.VersaoId, i => new Peca(i.ModeloId, i.Quantidade, i.PrecoUnitario * i.Quantidade,
            Precos.Centavos(custos.GetValueOrDefault(i.Id))));
        return [.. versoes.Select(v => new Venda(v.PedidoId, papelaria.Hoje(v.FechadoEm!.Value), v.Ajuste, v.Total, [.. pecas[v.Id]]))];
    }

    private static List<LinhaDeVendasResposta> PorTempo(List<Venda> vendas, string agrupar)
    {
        DateOnly Comeco(DateOnly dia) => agrupar switch
        {
            "semana" => dia.AddDays(-(((int)dia.DayOfWeek + 6) % 7)),
            "mes" => new(dia.Year, dia.Month, 1),
            _ => dia,
        };

        return [.. vendas.GroupBy(v => Comeco(v.Dia)).OrderBy(g => g.Key).Select(g =>
        {
            var (total, custo) = (g.Sum(v => v.Total), g.Sum(v => v.Custo));
            return new LinhaDeVendasResposta(g.Key, null, null, g.Count(), g.Sum(v => v.Quantidade), total, custo, total - custo);
        })];
    }

    private static async Task<List<LinhaDeVendasResposta>> PorModeloAsync(MaunzDbContext banco, List<Venda> vendas, CancellationToken ct)
    {
        var pecas = vendas.SelectMany(v => v.Pecas, (v, p) => (v.PedidoId, Peca: p)).ToList();
        var ids = pecas.Select(p => p.Peca.ModeloId).Distinct().ToList();
        // O modelo excluído continua com nome no que já foi vendido.
        var nomes = await banco.Modelos.IgnoreQueryFilters().Where(m => ids.Contains(m.Id)).ToDictionaryAsync(m => m.Id, m => m.Nome, ct);

        List<LinhaDeVendasResposta> linhas = [.. pecas.GroupBy(p => p.Peca.ModeloId).Select(g =>
        {
            var (total, custo) = (g.Sum(p => p.Peca.Total), g.Sum(p => p.Peca.Custo));
            return new LinhaDeVendasResposta(null, g.Key, nomes[g.Key], g.Select(p => p.PedidoId).Distinct().Count(), g.Sum(p => p.Peca.Quantidade),
                total, custo, total - custo);
        }).OrderByDescending(l => l.Total).ThenBy(l => l.Modelo)];

        var ajustados = vendas.Where(v => v.Ajuste != 0).ToList();
        var ajuste = ajustados.Sum(v => v.Ajuste);
        if (ajustados.Count > 0) linhas.Add(new(null, null, AjusteDePreco, ajustados.Count, 0, ajuste, 0m, ajuste));
        return linhas;
    }
}
