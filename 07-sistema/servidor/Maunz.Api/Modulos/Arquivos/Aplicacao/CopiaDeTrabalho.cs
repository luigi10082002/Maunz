using NetVips;

namespace Maunz.Api.Modulos.Arquivos.Aplicacao;

public sealed record ImagemPronta(byte[] Tela, byte[] Impressao, string Mime, string Extensao, int Largura, int Altura);

/// <summary>
/// Regrava a foto enviada em duas versões, com o tipo conferido pelo conteúdo, a orientação aplicada, a resolução original
/// e sem EXIF, GPS ou outro metadado: a de impressão mantém o perfil de cor e os pixels originais (RF32); a de tela vai em sRGB.
/// </summary>
public static class CopiaDeTrabalho
{
    /// <summary>Limite contra bomba de descompressão: arquivo pequeno que vira uma imagem enorme na memória.</summary>
    public const long MaximoDePixels = 64_000_000;

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    static CopiaDeTrabalho() => Cache.Max = 0; // cada foto é processada uma vez só

    public static (ImagemPronta? Imagem, string? Erro) Gerar(byte[] original)
    {
        var png = original.AsSpan().StartsWith(Png);
        if (!png && !original.AsSpan().StartsWith(Jpeg)) return (null, "Envie uma foto JPEG ou PNG.");
        try
        {
            // O cabeçalho já diz o tamanho: recusa antes de abrir os pixels.
            using var lida = png
                ? Image.PngloadBuffer(original, failOn: Enums.FailOn.Error)
                : Image.JpegloadBuffer(original, failOn: Enums.FailOn.Error);
            if ((long)lida.Width * lida.Height > MaximoDePixels)
                return (null, $"A foto passa de {MaximoDePixels / 1_000_000} milhões de pixels.");
            using var girada = lida.Autorot();
            using var cor = ParaSrgb(girada);
            var tela = png
                ? cor.PngsaveBuffer(keep: Enums.ForeignKeep.None)
                : cor.JpegsaveBuffer(q: 92, keep: Enums.ForeignKeep.None);
            var impressao = png
                ? girada.PngsaveBuffer(keep: Enums.ForeignKeep.Icc)
                : girada.JpegsaveBuffer(q: 95, subsampleMode: Enums.ForeignSubsample.Off, keep: Enums.ForeignKeep.Icc);
            return (new(tela, impressao, png ? "image/png" : "image/jpeg", png ? "png" : "jpg", cor.Width, cor.Height), null);
        }
        catch (VipsException)
        {
            return (null, "Não foi possível ler a foto. O arquivo pode estar incompleto.");
        }
    }

    private static Image ParaSrgb(Image imagem)
    {
        if (imagem.Contains("icc-profile-data"))
        {
            // Perfil estragado só aparece ao gerar os pixels: aí vale a conversão sem ele.
            try
            {
                using var convertida = imagem.IccTransform("srgb", embedded: true);
                return convertida.CopyMemory();
            }
            catch (VipsException) { }
        }
        return imagem.Colourspace(Enums.Interpretation.Srgb);
    }
}
