namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>
/// RN16 e seção 9.4: dpi no tamanho impresso. A foto cobre a área (zoom 1) e o zoom amplia, o que reduz o dpi.
/// </summary>
public static class QualidadeDaFoto
{
    public const decimal DpiMinimo = 200m;
    private const decimal MmPorPolegada = 25.4m;

    public static decimal Dpi(int larguraPx, int alturaPx, decimal larguraMm, decimal alturaMm, decimal zoom) =>
        MmPorPolegada * Math.Min(larguraPx / larguraMm, alturaPx / alturaMm) / zoom;

    /// <summary>Compara sem dividir, para a borda dos 200 dpi ser exata.</summary>
    public static bool Borrada(int larguraPx, int alturaPx, decimal larguraMm, decimal alturaMm, decimal zoom) =>
        MmPorPolegada * larguraPx < DpiMinimo * larguraMm * zoom || MmPorPolegada * alturaPx < DpiMinimo * alturaMm * zoom;
}
