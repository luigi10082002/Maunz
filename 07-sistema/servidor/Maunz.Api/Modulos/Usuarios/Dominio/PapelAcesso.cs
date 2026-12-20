namespace Maunz.Api.Modulos.Usuarios.Dominio;

/// <summary>Papéis do realm do Keycloak. O nome em snake_case é o valor do enum <c>papel_acesso</c> no banco.</summary>
public enum PapelAcesso
{
    Cliente,
    Papeleiro,
    Estoque,
    Financeiro,
    Admin,
}

public static class PapelAcessoExtensoes
{
    /// <summary>Nome do papel como aparece no token e nas políticas ("cliente", "papeleiro"...).</summary>
    public static string Nome(this PapelAcesso papel) => papel.ToString().ToLowerInvariant();

    public static bool TentarLer(string? texto, out PapelAcesso papel) =>
        Enum.TryParse(texto, ignoreCase: true, out papel) && Enum.IsDefined(papel);
}
