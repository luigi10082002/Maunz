namespace Maunz.Api.Modulos.Compras.Dominio;

/// <summary>Um insumo da compra, em embalagens do fornecedor. A quantidade por embalagem é copiada: mudar o cadastro não muda a compra.</summary>
public sealed class CompraItem
{
    private CompraItem() { }

    public CompraItem(Guid compraId, Guid insumoId, decimal embalagens, decimal quantidadePorEmbalagem, decimal precoTotal)
    {
        CompraId = compraId;
        InsumoId = insumoId;
        Embalagens = embalagens;
        QuantidadePorEmbalagem = quantidadePorEmbalagem;
        QuantidadeTotal = Total(embalagens, quantidadePorEmbalagem);
        PrecoTotal = precoTotal;
    }

    /// <summary>Com as 3 casas do banco.</summary>
    public static decimal Total(decimal embalagens, decimal quantidadePorEmbalagem) =>
        Math.Round(embalagens * quantidadePorEmbalagem, 3, MidpointRounding.AwayFromZero);

    /// <summary>Preço de uma unidade do insumo, com as 4 casas do banco (RN80).</summary>
    public decimal CustoUnitario => Math.Round(PrecoTotal / QuantidadeTotal, 4, MidpointRounding.AwayFromZero);

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid CompraId { get; private set; }
    public Guid InsumoId { get; private set; }
    public decimal Embalagens { get; private set; }
    public decimal QuantidadePorEmbalagem { get; private set; }

    /// <summary>Na unidade do insumo.</summary>
    public decimal QuantidadeTotal { get; private set; }
    public decimal PrecoTotal { get; private set; }
}

/// <summary>Qual pedido o item da compra atende, e com quanto (RN81: a compra também pode não ter pedido).</summary>
public sealed class CompraItemPedido(Guid compraItemId, Guid pedidoId, decimal quantidade)
{
    public Guid CompraItemId { get; private set; } = compraItemId;
    public Guid PedidoId { get; private set; } = pedidoId;
    public decimal Quantidade { get; private set; } = quantidade;
}
