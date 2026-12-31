using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pagar.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Pagar.Aplicacao;

/// <summary>A conta que a compra gera (RN90). Quem chama abre a transação e grava.</summary>
public static class ContasDeCompra
{
    /// <summary>Uma conta por compra, com o valor do pedido, na primeira chegada. Recebimento seguinte não gera outra, nem se a primeira foi cancelada.</summary>
    public static async Task GerarAsync(MaunzDbContext banco, Compra compra, decimal total, DateOnly recebidoEm, DateTimeOffset agora,
        CancellationToken ct)
    {
        // Compra só de brindes não deve nada.
        if (total <= 0 || await banco.ContasPagar.AnyAsync(c => c.CompraId == compra.Id, ct)) return;
        var condicao = await banco.Fornecedores.IgnoreQueryFilters().Where(f => f.Id == compra.FornecedorId)
            .Select(f => f.CondicaoPagamento).SingleAsync(ct);
        banco.Add(new ContaPagar(compra.FornecedorId, compra.Id, CategoriaDespesa.DeCompras, $"Compra nº {compra.Numero}", 1, 1, total,
            ContaPagar.VencimentoSugerido(condicao, recebidoEm), agora));
    }

    /// <summary>Na compra cancelada, a conta sem pagamento fica com o valor do que chegou; sem nada recebido, é cancelada. A que já tem pagamento não muda.</summary>
    public static async Task CancelarAbertasAsync(MaunzDbContext banco, Guid compraId, DateTimeOffset agora, CancellationToken ct)
    {
        // A mesma trava do pagamento: ninguém paga a conta enquanto ela é cancelada.
        await banco.Database.ExecuteSqlAsync($"SELECT 1 FROM conta_pagar WHERE compra_id = {compraId} ORDER BY id FOR UPDATE", ct);
        var abertas = await banco.ContasPagar
            .Where(c => c.CompraId == compraId && c.CanceladaEm == null
                && !banco.Pagamentos.Any(p => p.ContaId == c.Id && p.EstornadoEm == null))
            .ToListAsync(ct);
        if (abertas.Count == 0) return;

        var itens = await banco.CompraItens.AsNoTracking().Where(i => i.CompraId == compraId)
            .Select(i => new
            {
                i.PrecoTotal,
                i.QuantidadeTotal,
                Recebido = banco.MovimentosEstoque.Where(m => m.CompraItemId == i.Id).Sum(m => m.Quantidade),
            }).ToListAsync(ct);
        var recebido = Math.Round(itens.Sum(i => i.PrecoTotal * Math.Min(1m, i.Recebido / i.QuantidadeTotal)), 2);
        foreach (var conta in abertas)
        {
            if (recebido <= 0) conta.Cancelar(agora);
            else if (recebido < conta.Valor)
                conta.Atualizar(conta.FornecedorId, conta.CategoriaId, conta.Descricao, recebido, conta.Vencimento, agora);
        }
    }
}
