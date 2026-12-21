using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;

namespace Maunz.Api.Testes;

/// <summary>A fórmula do corte do elástico, comparada com os números que o próprio protótipo calcula (CA77).</summary>
public sealed class FormulasTestes
{
    private static readonly JsonElement Paridade = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Apoio", "paridade-elastico.json"))).RootElement;

    public static TheoryData<int> Gramaturas()
    {
        var dados = new TheoryData<int>();
        foreach (var caso in Paridade.GetProperty("casos").EnumerateArray()) dados.Add(caso.GetProperty("gramatura").GetInt32());
        return dados;
    }

    private static JsonElement Caso(int gramatura) =>
        Paridade.GetProperty("casos").EnumerateArray().Single(c => c.GetProperty("gramatura").GetInt32() == gramatura);

    // CA77
    [Theory]
    [MemberData(nameof(Gramaturas))]
    public void Corte_do_elastico_bate_com_o_do_prototipo_em_cada_gramatura(int gramatura)
    {
        var caso = Caso(gramatura);
        var contexto = new ContextoFormula(caso.GetProperty("alturaCapaMm").GetDecimal(), caso.GetProperty("folhas").GetInt32(),
            caso.GetProperty("espessuraFolhaMm").GetDecimal(), caso.GetProperty("espessuraCapaMm").GetDecimal());

        Assert.Equal(caso.GetProperty("grossuraMm").GetDouble(), (double)CorteElastico.GrossuraMm(contexto), 6);
        Assert.Equal(caso.GetProperty("corteElasticoMm").GetDouble(), (double)CorteElastico.Mm(contexto), 6);
        Assert.Equal(caso.GetProperty("corteElasticoMm").GetDouble() / 1000, (double)CorteElastico.Metros(contexto), 9);
    }

    [Fact]
    public void Constantes_da_formula_sao_as_do_prototipo()
    {
        var elastico = Paridade.GetProperty("elastico");
        Assert.Equal(CorteElastico.IlhosMm, elastico.GetProperty("ilhosMm").GetDecimal());
        Assert.Equal(CorteElastico.SobraParaPrenderMm, elastico.GetProperty("prenderMm").GetDecimal());
        Assert.Equal(CorteElastico.TensaoMm, elastico.GetProperty("tensaoMm").GetDecimal());
    }

    [Fact]
    public void Registro_so_tem_o_corte_do_elastico_e_ele_sai_em_metros()
    {
        var formula = Assert.Single(Formulas.Registro).Value;
        Assert.Equal("corte_elastico", formula.Nome);
        Assert.Equal(UnidadeMedida.M, formula.Unidade);
        Assert.Equal("corte_elastico", Formulas.Lista);
        Assert.Equal(0.2718m, Math.Round(formula.Calcular(new ContextoFormula(215m, 96, 0.1m, 1.9m)), 4));
    }
}
