using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Testes;

public class ValorOpcaoTestes
{
    private static JsonElement Ler(string json) => JsonDocument.Parse(json).RootElement;

    [Theory]
    [InlineData("cor", "\"#1f5560\"", """{"cor":"#1f5560"}""")]
    [InlineData("capa", """{"cor":"#fff","viva":"#000000"}""", """{"cor":"#fff","viva":"#000000"}""")]
    [InlineData("estampa", "\"Flores\"", """{"estampa":"flores"}""")]
    [InlineData("impressao", "\"pb\"", """{"impressao":"pb"}""")]
    [InlineData("acabamento", "\"fosco\"", """{"acabamento":"fosco"}""")]
    [InlineData("glossy", "\"sem\"", """{"glossy":false}""")]
    [InlineData("wireo", "\"28,6\"", """{"diametroMm":28.6}""")]
    [InlineData("wire-o", "15.9", """{"diametroMm":15.9}""")]
    [InlineData("miolo", """{"gramatura":90,"folhaMm":0.11}""", """{"gramatura":90,"folhaMm":0.11}""")]
    [InlineData("tag", "\"com\"", """{"presente":true}""")]
    [InlineData("elastico", """{"presente":false}""", """{"presente":false}""")]
    [InlineData("outra-parte", "\"qualquer coisa\"", "\"qualquer coisa\"")]
    public void Grava_sempre_no_formato_do_codigo(string codigo, string entrada, string gravado)
    {
        Assert.True(ValorOpcao.Normalizar(codigo, Ler(entrada), out var json, out _));
        Assert.Equal(gravado, json);
    }

    [Theory]
    [InlineData("cor", "\"azul\"")]
    [InlineData("cor", "{}")]
    [InlineData("cor", """{"cor":"#fff","outra":1}""")]
    [InlineData("estampa", "\"xadrez\"")]
    [InlineData("wireo", "\"grande\"")]
    [InlineData("wireo", "0")]
    [InlineData("miolo", """{"folhaMm":2}""")]
    [InlineData("tag", """{"presente":"sim"}""")]
    [InlineData("acabamento", "true")]
    public void Recusa_o_que_o_3d_nao_entende(string codigo, string entrada)
    {
        Assert.False(ValorOpcao.Normalizar(codigo, Ler(entrada), out _, out var esperado));
        Assert.NotEmpty(esperado);
    }

    [Fact]
    public void Publicacao_aponta_a_opcao_sem_aparencia()
    {
        var faltas = PublicacaoModelo.Faltas([new("Cor", PermissaoParte.Lista, 1, true, null, ["Azul"])]);
        Assert.Equal("A opção \"Azul\" da parte \"Cor\" não diz como aparece no 3D.", Assert.Single(faltas));
    }
}
