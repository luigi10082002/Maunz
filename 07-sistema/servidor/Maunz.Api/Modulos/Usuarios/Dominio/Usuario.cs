namespace Maunz.Api.Modulos.Usuarios.Dominio;

/// <summary>Cópia local de quem entra pelo Keycloak. Senha e sessão ficam só lá.</summary>
public sealed class Usuario
{
    private readonly List<UsuarioPapel> _papeis = [];

    private Usuario() { }

    public Usuario(Guid keycloakSub, string nome, string email, DateTimeOffset agora)
    {
        Id = Guid.CreateVersion7();
        KeycloakSub = keycloakSub;
        Nome = nome;
        Email = email;
        Ativo = true;
        CriadoEm = agora;
        AtualizadoEm = agora;
    }

    public Guid Id { get; private set; }
    public Guid KeycloakSub { get; private set; }
    public string Nome { get; private set; } = "";
    public string Email { get; private set; } = "";
    public string? Telefone { get; private set; }
    public bool Ativo { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public DateTimeOffset AtualizadoEm { get; private set; }
    public IReadOnlyCollection<UsuarioPapel> Papeis => _papeis;

    private const string DominioAnonimizado = "@anonimizado.invalid";

    /// <summary>Conta que passou pela exclusão dos dados: não entra mais, mesmo com um token ainda válido.</summary>
    public bool Anonimizado => Email.EndsWith(DominioAnonimizado, StringComparison.Ordinal);

    /// <summary>O <c>sub</c> fica: é o que recusa o token antigo e permite repetir a remoção no Keycloak.</summary>
    public void Anonimizar(DateTimeOffset agora)
    {
        Nome = "Usuário anonimizado";
        Email = Id.ToString("N") + DominioAnonimizado; // único, como o índice exige
        Telefone = null;
        Ativo = false;
        AtualizadoEm = agora;
    }

    /// <summary>Copia nome e e-mail do token. Devolve true se algo mudou.</summary>
    public bool AtualizarDados(string nome, string email, DateTimeOffset agora)
    {
        if (Nome == nome && Email == email) return false;
        Nome = nome;
        Email = email;
        AtualizadoEm = agora;
        return true;
    }

    /// <summary>Deixa os papéis iguais aos do token. Devolve true se algo mudou.</summary>
    public bool SincronizarPapeis(IReadOnlySet<PapelAcesso> doToken, DateTimeOffset agora)
    {
        var mudou = _papeis.RemoveAll(p => !doToken.Contains(p.Papel)) > 0;
        foreach (var papel in doToken.Where(p => _papeis.All(x => x.Papel != p)))
        {
            _papeis.Add(new UsuarioPapel(Id, papel, agora));
            mudou = true;
        }
        return mudou;
    }
}

public sealed class UsuarioPapel(Guid usuarioId, PapelAcesso papel, DateTimeOffset atualizadoEm)
{
    public Guid UsuarioId { get; private set; } = usuarioId;
    public PapelAcesso Papel { get; private set; } = papel;
    public DateTimeOffset AtualizadoEm { get; private set; } = atualizadoEm;
}
