using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Compras.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Compras.Entrega;

/// <summary>O que já foi comprado para um pedido; serve ao alerta (UC10) e à devolução sugerida (CA42).</summary>
public static class ComprasDoPedido
{
    /// <summary>Compra enviada ou com material recebido; rascunho e cancelada sem nada recebido não são compra.</summary>
    public static Task<bool> HouveAsync(MaunzDbContext banco, Guid pedidoId, CancellationToken ct) =>
        (from v in banco.CompraItemPedidos
         where v.PedidoId == pedidoId
         join i in banco.CompraItens on v.CompraItemId equals i.Id
         join c in banco.Compras on i.CompraId equals c.Id
         where c.Status != StatusCompra.Rascunho
             && (c.Status != StatusCompra.Cancelada || banco.MovimentosEstoque.Any(m => m.CompraItemId == i.Id))
         select v).AnyAsync(ct);

    public static async Task<decimal> CustoAsync(MaunzDbContext banco, Guid pedidoId, CancellationToken ct)
    {
        var linhas = await (from v in banco.CompraItemPedidos
                            where v.PedidoId == pedidoId
                            join i in banco.CompraItens on v.CompraItemId equals i.Id
                            join c in banco.Compras on i.CompraId equals c.Id
                            select new
                            {
                                c.Status,
                                i.PrecoTotal,
                                i.QuantidadeTotal,
                                Recebido = banco.MovimentosEstoque.Where(m => m.CompraItemId == i.Id).Sum(m => m.Quantidade),
                                Ligada = v.Quantidade,
                                Soma = banco.CompraItemPedidos.Where(o => o.CompraItemId == i.Id).Sum(o => o.Quantidade),
                            }).ToListAsync(ct);
        var custo = linhas.Sum(l => CustoComprado.DoPedido(l.Status, l.PrecoTotal, l.QuantidadeTotal, l.Recebido, l.Ligada, l.Soma));
        return Math.Round(custo, 2, MidpointRounding.AwayFromZero);
    }
}
