using NetVips;

namespace Maunz.Api.Modulos.Usuarios.Aplicacao;

/// <summary>Regrava o logotipo como PNG em sRGB, reduzido e sem metadado algum. SVG e outros tipos são recusados pelo conteúdo.</summary>
public static class Logotipo
{
    public const int TamanhoMaximo = 2 * 1024 * 1024;
    public const int LadoMaximo = 800;
    private const long MaximoDePixels = 16_000_000;

    public static (byte[]? Png, string? Erro) Regravar(byte[] original)
    {
        var bytes = original.AsSpan();
        var png = bytes.StartsWith([(byte)0x89, (byte)'P', (byte)'N', (byte)'G', (byte)0x0D, (byte)0x0A, (byte)0x1A, (byte)0x0A]);
        var jpeg = bytes.StartsWith([(byte)0xFF, (byte)0xD8, (byte)0xFF]);
        var webp = bytes.Length > 12 && bytes.StartsWith("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8);
        if (!png && !jpeg && !webp) return (null, "Envie o logotipo em PNG, JPEG ou WebP.");
        try
        {
            using var lida = png ? Image.PngloadBuffer(original, failOn: Enums.FailOn.Error)
                : jpeg ? Image.JpegloadBuffer(original, failOn: Enums.FailOn.Error)
                : Image.WebploadBuffer(original, failOn: Enums.FailOn.Error);
            if ((long)lida.Width * lida.Height > MaximoDePixels) return (null, $"A imagem passa de {MaximoDePixels / 1_000_000} milhões de pixels.");
            // thumbnail aplica a orientação, converte para sRGB e só reduz.
            using var menor = Image.ThumbnailBuffer(original, LadoMaximo, height: LadoMaximo, size: Enums.Size.Down, failOn: Enums.FailOn.Error);
            return (menor.PngsaveBuffer(keep: Enums.ForeignKeep.None), null);
        }
        catch (VipsException)
        {
            return (null, "Não foi possível ler a imagem. O arquivo pode estar incompleto.");
        }
    }
}
