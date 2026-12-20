namespace Maunz.Api.Modulos.Cadastros.Dominio;

/// <summary>Quem vende os insumos.</summary>
public sealed class Fornecedor : RegistroRastreado
{
    private Fornecedor() { }

    public Fornecedor(string nome, string? contato, string? telefone, string? email, string? observacao, int? prazoEntregaDias, string? condicaoPagamento, Guid? usuarioId, DateTimeOffset agora)
    {
        Nome = nome;
        Contato = contato;
        Telefone = telefone;
        Email = email;
        Observacao = observacao;
        PrazoEntregaDias = prazoEntregaDias;
        CondicaoPagamento = condicaoPagamento;
        Criar(usuarioId, agora);
    }

    public string Nome { get; private set; } = "";
    public string? Contato { get; private set; }
    public string? Telefone { get; private set; }
    public string? Email { get; private set; }
    public string? Observacao { get; private set; }
    public int? PrazoEntregaDias { get; private set; }
    public string? CondicaoPagamento { get; private set; }

    /// <summary>Troca os dados editáveis. Quem alterou e quando o rastro do SaveChanges anota.</summary>
    public void Atualizar(string nome, string? contato, string? telefone, string? email, string? observacao, int? prazoEntregaDias, string? condicaoPagamento, DateTimeOffset agora)
    {
        Nome = nome;
        Contato = contato;
        Telefone = telefone;
        Email = email;
        Observacao = observacao;
        PrazoEntregaDias = prazoEntregaDias;
        CondicaoPagamento = condicaoPagamento;
        Alterar(null, agora);
    }
}
