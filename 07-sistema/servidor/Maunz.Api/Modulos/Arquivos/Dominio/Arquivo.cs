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
    /// <summary>Quando a foto foi apagada no sistema; daqui em diante nada a mostra.</summary>
    public DateTimeOffset? ExcluidoEm { get; private set; }
    /// <summary>Quando o conteúdo saiu do armazenamento. Nulo com <see cref="ExcluidoEm"/> preenchido é objeto a apagar.</summary>
    public DateTimeOffset? ObjetoApagadoEm { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = criadoEm;
    /// <summary>Quantas vezes o armazenamento falhou ao apagar, e o motivo da última.</summary>
    public short TentativasExclusao { get; private set; }
    public string? ErroExclusao { get; private set; }

    /// <summary>Para quando o conteúdo já saiu do armazenamento.</summary>
    public void MarcarExcluido(DateTimeOffset agora)
    {
        IniciarExclusao(agora);
        ConfirmarObjetoApagado(agora);
    }

    public void IniciarExclusao(DateTimeOffset agora) => ExcluidoEm = agora;

    public void ConfirmarObjetoApagado(DateTimeOffset agora)
    {
        ObjetoApagadoEm = agora;
        ErroExclusao = null;
    }

    public void FalharExclusao(string erro)
    {
        if (TentativasExclusao < short.MaxValue) TentativasExclusao++;
        ErroExclusao = erro.Length > 500 ? erro[..500] : erro;
    }

    /// <summary><see cref="Chave"/> é a versão de tela; a de impressão fica ao lado. Apagar a foto apaga as duas.</summary>
    public static string ChaveDeImpressao(string chave) => "impressao/" + chave;
}
