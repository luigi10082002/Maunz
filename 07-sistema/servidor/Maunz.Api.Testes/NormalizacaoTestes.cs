using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Entrega;

namespace Maunz.Api.Testes;

public sealed class NormalizacaoTestes
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("  Ana  ", "Ana")]
    public void Texto_vazio_ou_so_espacos_vira_nulo(string? entrada, string? esperado) =>
        Assert.Equal(esperado, Normalizacao.TextoOuNulo(entrada));

    [Theory]
    [InlineData("123.456.789-09", "12345678909")]
    [InlineData("12345678909", "12345678909")]
    [InlineData(" . - ", null)]
    [InlineData(null, null)]
    public void Cpf_perde_a_pontuacao(string? entrada, string? esperado) =>
        Assert.Equal(esperado, Normalizacao.SomenteDigitos(entrada));

    [Fact]
    public void Entrada_do_cliente_normaliza_todos_os_campos()
    {
        var dados = new ClienteEntrada(" Ana ", "  ", "", "123.456.789-09", " ").Normalizar();

        Assert.Equal(new ClienteEntrada("Ana", null, null, "12345678909", null), dados);
    }

    [Theory]
    [InlineData("Ana", null, null, null, false)]
    [InlineData("Ana", "a@b.com", null, null, true)]
    [InlineData("Ana", null, "11999990000", null, true)]
    [InlineData("Ana", "invalido", null, null, false)]
    [InlineData("Ana", null, "1199", "123", false)]
    [InlineData(null, null, "1199", null, false)]
    public void Validador_aplica_as_regras(string? nome, string? email, string? telefone, string? cpf, bool valido) =>
        Assert.Equal(valido, new ClienteValidador().Validate(new ClienteEntrada(nome, email, telefone, cpf, null)).IsValid);
}
