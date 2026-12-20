namespace Maunz.Api.Infra.Rastro;

/// <summary>Id (da tabela usuario) de quem fez a requisição. Preenchido por <see cref="UsuarioAtualFiltro"/>; o rastro lê daqui.</summary>
public sealed class UsuarioAtual
{
    public Guid? Id { get; set; }
}
