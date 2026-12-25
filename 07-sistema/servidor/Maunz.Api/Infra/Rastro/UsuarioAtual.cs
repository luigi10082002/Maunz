namespace Maunz.Api.Infra.Rastro;

/// <summary>Quem fez a requisição. Preenchido por <see cref="UsuarioAtualFiltro"/>; o rastro lê daqui.</summary>
public sealed class UsuarioAtual
{
    /// <summary>Id na tabela usuario.</summary>
    public Guid? Id { get; set; }

    /// <summary>Quem não é papeleiro só enxerga o que é do próprio cadastro (<see cref="ClienteId"/>).</summary>
    public bool Papeleiro { get; set; }

    /// <summary>Cadastro ligado à conta do cliente; nulo para a equipe e para quem não confirmou o e-mail.</summary>
    public Guid? ClienteId { get; set; }
}
