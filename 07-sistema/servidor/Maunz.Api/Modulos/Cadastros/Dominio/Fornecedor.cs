namespace Maunz.Api.Modulos.Cadastros.Dominio;

/// <summary>Quem vende os insumos.</summary>
public sealed class Fornecedor : RegistroRastreado
{
    private Fornecedor() { }

    public Fornecedor(string nome, string? contato, string? telefone, string? email, string? observacao, Guid? usuarioId, DateTimeOffset agora)
    {
        Nome = nome;
        Contato = contato;
        Telefone = telefone;
        Email = email;
        Observacao = observacao;
        Criar(usuarioId, agora);
    }

    public string Nome { get; private set; } = "";
    public string? Contato { get; private set; }
    public string? Telefone { get; private set; }
    public string? Email { get; private set; }
    public string? Observacao { get; private set; }
}
