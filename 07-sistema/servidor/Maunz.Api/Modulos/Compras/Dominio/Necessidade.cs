namespace Maunz.Api.Modulos.Compras.Dominio;

/// <summary>Quanto comprar de um insumo (RN77, RN78). Funções puras; quantidades na unidade do insumo.</summary>
public static class Necessidade
{
    /// <summary>Consumo dos pedidos menos o saldo e o que falta receber, com o estoque mínimo se pedido. Nunca negativa.</summary>
    public static decimal Calcular(decimal consumo, decimal saldo, decimal aReceber, decimal estoqueMinimo) =>
        Math.Max(0m, consumo + estoqueMinimo - saldo - aReceber);

    /// <summary>Arredonda para cima em embalagens inteiras do fornecedor.</summary>
    public static decimal Embalagens(decimal necessidade, decimal quantidadePorEmbalagem) =>
        Math.Ceiling(necessidade / quantidadePorEmbalagem);
}
