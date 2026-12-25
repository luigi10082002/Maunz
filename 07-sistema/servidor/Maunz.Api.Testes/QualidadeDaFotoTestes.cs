using Maunz.Api.Modulos.Pedidos.Dominio;

namespace Maunz.Api.Testes;

/// <summary>CA100: o cálculo do dpi nas bordas. Numa área de 254 mm (10 polegadas), 2000 px são 200 dpi.</summary>
public sealed class QualidadeDaFotoTestes
{
    [Theory]
    [InlineData(1999, 2000, 1, true, 199.9)]
    [InlineData(2000, 1999, 1, true, 199.9)] // vale o lado pior
    [InlineData(2000, 2000, 1, false, 200)]
    [InlineData(2000, 4000, 1, false, 200)] // o que sobra é cortado
    [InlineData(4000, 4000, 2, false, 200)] // o zoom divide o dpi
    [InlineData(3999, 4000, 2, true, 199.95)]
    public void Borda_dos_200_dpi(int largura, int altura, int zoom, bool borrada, double dpi)
    {
        Assert.Equal(borrada, QualidadeDaFoto.Borrada(largura, altura, 254m, 254m, zoom));
        Assert.Equal((decimal)dpi, QualidadeDaFoto.Dpi(largura, altura, 254m, 254m, zoom));
    }
}
