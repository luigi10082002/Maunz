namespace Maunz.Api.Modulos.Cadastros.Dominio;

/// <summary>Rastro comum: quem criou e alterou e a versão para a concorrência otimista.</summary>
public abstract class RegistroComRastro
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();
    public DateTimeOffset CriadoEm { get; protected set; }
    public Guid? CriadoPor { get; protected set; }
    public DateTimeOffset AtualizadoEm { get; protected set; }
    public Guid? AtualizadoPor { get; protected set; }
    public int Versao { get; protected set; } = 1;

    protected void Criar(Guid? usuarioId, DateTimeOffset agora)
    {
        CriadoEm = AtualizadoEm = agora;
        CriadoPor = AtualizadoPor = usuarioId;
    }

    /// <summary>Marca uma alteração: sobe a versão e anota quem e quando.</summary>
    protected void Alterar(Guid? usuarioId, DateTimeOffset agora)
    {
        Versao++;
        AtualizadoEm = agora;
        AtualizadoPor = usuarioId;
    }

    private readonly List<string> _relacoesAlteradas = [];

    /// <summary>Listas ligadas (ex.: fornecedores do insumo) trocadas nesta gravação, para a auditoria citar pelo nome.</summary>
    public IEnumerable<string> RelacoesAlteradas() => _relacoesAlteradas;

    protected void MarcarRelacao(string nome)
    {
        if (!_relacoesAlteradas.Contains(nome)) _relacoesAlteradas.Add(nome);
    }
}

/// <summary>Rastro dos cadastros, que também têm exclusão lógica.</summary>
public abstract class RegistroRastreado : RegistroComRastro
{
    public DateTimeOffset? ExcluidoEm { get; protected set; }

    public void Excluir(Guid? usuarioId, DateTimeOffset agora)
    {
        ExcluidoEm = agora;
        Alterar(usuarioId, agora);
    }
}
