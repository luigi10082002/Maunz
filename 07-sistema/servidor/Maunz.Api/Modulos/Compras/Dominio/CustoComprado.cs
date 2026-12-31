namespace Maunz.Api.Modulos.Compras.Dominio;

/// <summary>Quanto de um item de compra pesa sobre um pedido ligado a ele (CA42).</summary>
public static class CustoComprado
{
    /// <summary>
    /// Rateio pelo que foi ligado, sem passar do preço pago: a sobra do item não é de ninguém, e a soma ligada além do comprado
    /// divide o preço. Compra cancelada só conta a parte que chegou. Sem arredondar: quem chama soma e arredonda.
    /// </summary>
    public static decimal DoPedido(StatusCompra status, decimal precoTotal, decimal quantidadeTotal, decimal recebido, decimal ligada, decimal somaLigada)
    {
        if (status == StatusCompra.Rascunho) return 0m;
        var custo = precoTotal * ligada / Math.Max(quantidadeTotal, somaLigada);
        return status == StatusCompra.Cancelada ? custo * Math.Min(1m, recebido / quantidadeTotal) : custo;
    }
}
