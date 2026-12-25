namespace Maunz.Api.Modulos.Arquivos.Dominio;

public enum TipoArquivo { Foto, Referencia, Estampa, Impressao }

/// <summary>Registro de um arquivo. O conteúdo fica no armazenamento privado, fora do banco.</summary>
public sealed class Arquivo(Guid usuarioId, TipoArquivo tipo, string chave, string mime, long tamanhoBytes, int? larguraPx, int? alturaPx,
    DateTimeOffset criadoEm)
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; } = usuarioId;
    public TipoArquivo Tipo { get; private set; } = tipo;
    public string Chave { get; private set; } = chave;
    public string Mime { get; private set; } = mime;
    public long TamanhoBytes { get; private set; } = tamanhoBytes;
    public int? LarguraPx { get; private set; } = larguraPx;
    public int? AlturaPx { get; private set; } = alturaPx;
    /// <summary>Quando o conteúdo foi apagado.</summary>
    public DateTimeOffset? ExcluidoEm { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = criadoEm;

    /// <summary><see cref="Chave"/> é a versão de tela; a de impressão fica ao lado. Apagar a foto apaga as duas.</summary>
    public static string ChaveDeImpressao(string chave) => "impressao/" + chave;
}
