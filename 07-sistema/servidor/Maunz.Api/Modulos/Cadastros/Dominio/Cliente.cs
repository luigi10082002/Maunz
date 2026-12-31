namespace Maunz.Api.Modulos.Cadastros.Dominio;

/// <summary>Quem compra. A conta é opcional: o papeleiro cadastra quem pede no balcão ou pelo WhatsApp.</summary>
public sealed class Cliente : RegistroRastreado
{
    private Cliente() { }

    public Cliente(string nome, string? email, string? telefone, string? cpf, string? observacao, Guid? usuarioId, DateTimeOffset agora)
    {
        Nome = nome;
        Email = email;
        Telefone = telefone;
        Cpf = cpf;
        Observacao = observacao;
        Criar(usuarioId, agora);
    }

    public Guid? UsuarioId { get; private set; }
    public string Nome { get; private set; } = "";
    public string? Email { get; private set; }
    public string? Telefone { get; private set; }
    public string? Cpf { get; private set; }
    public string? Observacao { get; private set; }
    public DateTimeOffset? AnonimizadoEm { get; private set; }

    public const string NomeAnonimizado = "Cliente anonimizado";

    /// <summary>RN74: apaga o que identifica a pessoa. O cadastro sai das listas, e os pedidos continuam apontando para ele.</summary>
    public void Anonimizar(Guid? usuarioId, DateTimeOffset agora)
    {
        Nome = NomeAnonimizado;
        Email = Telefone = Cpf = Observacao = null;
        AnonimizadoEm = agora;
        ExcluidoEm ??= agora;
        Alterar(usuarioId, agora);
    }

    public void LigarConta(Guid usuarioId, DateTimeOffset agora)
    {
        UsuarioId = usuarioId;
        Alterar(null, agora);
    }

    public void Desligar() => UsuarioId = null;

    /// <summary>Troca os dados editáveis. Quem alterou e quando o rastro do SaveChanges anota.</summary>
    public void Atualizar(string nome, string? email, string? telefone, string? cpf, string? observacao, DateTimeOffset agora)
    {
        Nome = nome;
        Email = email;
        Telefone = telefone;
        Cpf = cpf;
        Observacao = observacao;
        Alterar(null, agora);
    }
}
