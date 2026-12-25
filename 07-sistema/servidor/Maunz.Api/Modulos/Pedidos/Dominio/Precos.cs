namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>
/// Cálculo de preço (RN02 e RN56). Centavos arredondados para longe do zero (0,005 vira 0,01), em cada preço unitário
/// (o que o cliente vê na linha) e no ajuste; o total só soma valores já arredondados.
/// </summary>
public static class Precos
{
    public static decimal Centavos(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);

    /// <summary>Preço base mais os acréscimos (que podem ser desconto). A peça nunca fica abaixo de zero.</summary>
    public static decimal Unitario(decimal precoBase, IEnumerable<decimal> acrescimos) =>
        Math.Max(0m, Centavos(precoBase + acrescimos.Sum()));

    /// <summary>Parte do total cobrada como sinal; o saldo é o resto, para as duas fecharem o total.</summary>
    public static decimal Sinal(decimal total, decimal percentual) => Centavos(total * percentual / 100m);

    /// <summary>Soma dos itens vezes a quantidade, mais o ajuste. Nulo quando o desconto do ajuste passa da soma.</summary>
    public static decimal? Total(IEnumerable<(decimal Unitario, int Quantidade)> itens, decimal ajuste)
    {
        var total = itens.Sum(i => Centavos(i.Unitario) * i.Quantidade) + Centavos(ajuste);
        return total < 0 ? null : total;
    }
}
