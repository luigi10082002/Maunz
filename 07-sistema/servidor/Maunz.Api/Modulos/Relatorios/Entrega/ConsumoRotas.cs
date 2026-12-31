using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Relatorios.Entrega;

/// <summary>Quantidades positivas, na unidade do insumo.</summary>
public sealed record LinhaDeConsumoResposta(Guid InsumoId, string Insumo, string Unidade, decimal Producao, decimal Perda, decimal CustoProducao,
    decimal CustoPerda, decimal Custo);

public sealed record ConsumoResposta(DateOnly De, DateOnly Ate, decimal CustoProducao, decimal CustoPerda, decimal Custo,
    IReadOnlyList<LinhaDeConsumoResposta> Linhas);

/// <summary>
/// Consumo de insumos do período pelo livro de estoque, só leitura: saídas de produção e perdas, menos as estornadas, pelo custo gravado
/// no movimento. O estoque vê o custo, como no histórico de movimentos; a RN94 é do painel.
/// </summary>
public sealed class ConsumoRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas) =>
        rotas.MapGet("/api/v1/relatorios/consumo", Obter)
            .RequireAuthorization("papeleiro_ou_estoque")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Relatórios")
            .WithName("ConsultarConsumo")
            .WithSummary($"Consumo e perdas de insumos do período (de=AAAA-MM-DD&ate=AAAA-MM-DD, até {Periodo.MaximoDeDias} dias); formato=csv baixa as linhas.")
            .Produces<ConsumoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

    private static async Task<IResult> Obter(MaunzDbContext banco, CancellationToken ct, string? de = null, string? ate = null, string? formato = null)
    {
        if (Periodo.Ler(de, ate, formato, out var primeiro, out var ultimo) is { } invalido) return invalido;
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        var (inicio, fim) = VendasRotas.Intervalo(primeiro, ultimo, papelaria.Fuso);

        var somas = await banco.MovimentosEstoque
            .Where(m => m.CriadoEm >= inicio && m.CriadoEm < fim)
            .Where(m => m.Tipo == TipoMovimento.SaidaProducao || m.Tipo == TipoMovimento.Perda)
            .Where(m => !banco.MovimentosEstoque.Any(e => e.EstornaId == m.Id))
            .GroupBy(m => new { m.InsumoId, m.Tipo })
            .Select(g => new { g.Key.InsumoId, g.Key.Tipo, Quantidade = -g.Sum(m => m.Quantidade), Custo = -g.Sum(m => m.Quantidade * m.CustoUnitario) })
            .ToListAsync(ct);
        var ids = somas.Select(s => s.InsumoId).Distinct().ToList();
        // O insumo excluído continua no que já foi gasto.
        var insumos = await banco.Insumos.IgnoreQueryFilters().AsNoTracking().Where(i => ids.Contains(i.Id))
            .OrderBy(i => i.Nome).ThenBy(i => i.Id).ToListAsync(ct);

        var porInsumo = somas.ToLookup(s => s.InsumoId);
        var linhas = insumos.Select(i =>
        {
            var producao = porInsumo[i.Id].SingleOrDefault(s => s.Tipo == TipoMovimento.SaidaProducao);
            var perda = porInsumo[i.Id].SingleOrDefault(s => s.Tipo == TipoMovimento.Perda);
            var (custoProducao, custoPerda) = (Precos.Centavos(producao?.Custo ?? 0), Precos.Centavos(perda?.Custo ?? 0));
            return new LinhaDeConsumoResposta(i.Id, i.Nome, Insumos.TextoDaUnidade(i.Unidade), producao?.Quantidade ?? 0, perda?.Quantidade ?? 0,
                custoProducao, custoPerda, custoProducao + custoPerda);
        }).ToList();

        if (formato == "csv")
            return Csv.Arquivo("consumo", primeiro, ultimo,
                ["Insumo", "Unidade", "Produção", "Perda", "Custo da produção", "Custo da perda", "Custo"],
                linhas.Select(l => new object?[] { l.Insumo, l.Unidade, l.Producao, l.Perda, l.CustoProducao, l.CustoPerda, l.Custo }));

        return Results.Ok(new ConsumoResposta(primeiro, ultimo, linhas.Sum(l => l.CustoProducao), linhas.Sum(l => l.CustoPerda), linhas.Sum(l => l.Custo),
            linhas));
    }
}
