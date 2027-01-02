using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pagar.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Pagar.Aplicacao;

/// <summary>A conta que a compra gera (RN90). Quem chama abre a transação e grava.</summary>
public static class ContasDeCompra
{
    /// <summary>Uma conta por prazo da condição do fornecedor, somando o valor do pedido, na primeira chegada. Recebimento seguinte não gera outra, nem se a primeira foi cancelada.</summary>
    public static async Task GerarAsync(MaunzDbContext banco, Compra compra, decimal total, DateOnly recebidoEm, DateTimeOffset agora,
        CancellationToken ct)
    {
        // Compra só de brindes não deve nada.
        if (total <= 0 || await banco.ContasPagar.AnyAsync(c => c.CompraId == compra.Id, ct)) return;
        var condicao = await banco.Fornecedores.IgnoreQueryFilters().Where(f => f.Id == compra.FornecedorId)
            .Select(f => f.CondicaoPagamento).SingleAsync(ct);
        var prazos = ContaPagar.Prazos(condicao);
        // Sem um centavo para cada parcela, fica uma conta só.
        if (total * 100 < prazos.Length) prazos = [prazos[0]];
        var valores = ContaPagar.Dividir(total, prazos.Length);
        for (var i = 0; i < prazos.Length; i++)
            banco.Add(new ContaPagar(compra.FornecedorId, compra.Id, CategoriaDespesa.DeCompras, $"Compra nº {compra.Numero}", (short)(i + 1),
                (short)prazos.Length, valores[i], recebidoEm.AddDays(prazos[i]), agora));
    }

    /// <summary>Na compra cancelada, as contas passam a somar o que chegou, cortando da última parcela para a primeira. A que já tem pagamento não muda.</summary>
    public static async Task CancelarAbertasAsync(MaunzDbContext banco, Guid compraId, DateTimeOffset agora, CancellationToken ct)
    {
        // A mesma trava do pagamento: ninguém paga a conta enquanto ela é cancelada.
        await banco.Database.ExecuteSqlAsync($"SELECT 1 FROM conta_pagar WHERE compra_id = {compraId} ORDER BY id FOR UPDATE", ct);
        var ativas = banco.ContasPagar.Where(c => c.CompraId == compraId && c.CanceladaEm == null);
        var abertas = await ativas.Where(c => !banco.Pagamentos.Any(p => p.ContaId == c.Id && p.EstornadoEm == null))
            .OrderByDescending(c => c.Parcela).ToListAsync(ct);
        if (abertas.Count == 0) return;

        var itens = await banco.CompraItens.AsNoTracking().Where(i => i.CompraId == compraId)
            .Select(i => new
            {
                i.PrecoTotal,
                i.QuantidadeTotal,
                Recebido = banco.MovimentosEstoque.Where(m => m.CompraItemId == i.Id).Sum(m => m.Quantidade),
            }).ToListAsync(ct);
        var recebido = Math.Round(itens.Sum(i => i.PrecoTotal * Math.Min(1m, i.Recebido / i.QuantidadeTotal)), 2);
        var excesso = await ativas.SumAsync(c => c.Valor, ct) - recebido;
        foreach (var conta in abertas)
        {
            if (excesso <= 0) break;
            var valor = conta.Valor;
            if (excesso >= valor) conta.Cancelar(agora);
            else conta.Atualizar(conta.FornecedorId, conta.CategoriaId, conta.Descricao, valor - excesso, conta.Vencimento, agora);
            excesso -= valor;
        }
    }
}
