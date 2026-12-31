using System.Globalization;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Producao.Aplicacao;

/// <summary>A baixa dos insumos ao iniciar a produção (RN86).</summary>
internal static class BaixaDeInsumos
{
    /// <summary>
    /// Inclui uma saída por item e insumo, pelo consumo do aceite e o custo de agora, sem gravar: entra na transação de quem chama.
    /// Devolve os alertas (saldo negativo e item sem consumo), que não impedem a produção.
    /// </summary>
    public static async Task<List<string>> LancarAsync(MaunzDbContext banco, PedidoVersao versao, Guid? usuarioId, DateTimeOffset agora,
        CancellationToken ct)
    {
        var itens = versao.Itens.Select(i => i.Id).ToList();
        var consumos = await banco.ItemConsumos.AsNoTracking().Where(c => itens.Contains(c.ItemId)).ToListAsync(ct);
        var alertas = versao.Itens.Where(i => consumos.All(c => c.ItemId != i.Id)).OrderBy(i => i.Sequencia)
            .Select(i => $"O item {i.Sequencia} não tem consumo gravado: nada foi baixado por ele.").ToList();

        // A mesma trava do estoque, em ordem de id, para não cruzar com um inventário ou um recebimento.
        var ids = consumos.Select(c => c.InsumoId).Distinct().ToList();
        await banco.Database.ExecuteSqlAsync($"SELECT 1 FROM insumo WHERE id = ANY ({ids}) ORDER BY id FOR UPDATE", ct);
        var insumos = await banco.Insumos.IgnoreQueryFilters().AsNoTracking().Where(i => ids.Contains(i.Id))
            .OrderBy(i => i.Nome).ThenBy(i => i.Id).ToListAsync(ct);
        var saldos = await banco.MovimentosEstoque.Where(m => ids.Contains(m.InsumoId)).GroupBy(m => m.InsumoId)
            .Select(g => new { g.Key, Total = g.Sum(m => m.Quantidade) }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);

        var portugues = CultureInfo.GetCultureInfo("pt-BR");
        foreach (var insumo in insumos)
        {
            var doInsumo = consumos.Where(c => c.InsumoId == insumo.Id).ToList();
            banco.AddRange(doInsumo.Select(c =>
                MovimentoEstoque.BaixaDeProducao(c.ItemId, insumo.Id, c.Quantidade, insumo.CustoUnitario, usuarioId, agora)));
            var saldo = saldos.GetValueOrDefault(insumo.Id) - doInsumo.Sum(c => c.Quantidade);
            if (saldo < 0)
                alertas.Add($"Saldo negativo de {insumo.Nome}: {saldo.ToString("0.###", portugues)} {Insumos.TextoDaUnidade(insumo.Unidade)}.");
        }
        return alertas;
    }
}
