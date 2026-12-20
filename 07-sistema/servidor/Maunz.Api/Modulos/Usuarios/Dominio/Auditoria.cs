namespace Maunz.Api.Modulos.Usuarios.Dominio;

public enum AcaoAuditoria
{
    Criou,
    Alterou,
    Excluiu,
}

/// <summary>Quem criou, alterou ou excluiu cada registro. Só ids, sem dados pessoais. O banco recusa UPDATE e DELETE.</summary>
public sealed class Auditoria(Guid? usuarioId, string tabela, Guid registroId, AcaoAuditoria acao, string? alteracoes, DateTimeOffset criadoEm)
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid? UsuarioId { get; private set; } = usuarioId;
    public string Tabela { get; private set; } = tabela;
    public Guid RegistroId { get; private set; } = registroId;
    public AcaoAuditoria Acao { get; private set; } = acao;
    /// <summary>JSON com os campos mudados (antes e depois), sem dados pessoais.</summary>
    public string? Alteracoes { get; private set; } = alteracoes;
    public DateTimeOffset CriadoEm { get; private set; } = criadoEm;
}
