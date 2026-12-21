namespace Maunz.Api.Modulos.Cadastros.Dominio.Formulas;

/// <summary>
/// Corte do elástico, igual a <c>medidas().corteElastico</c> do protótipo:
/// altura da capa + 2 × grossura + 2 × ilhós + 2 × sobra para prender − tensão,
/// com grossura = folhas × espessura da folha + 2 × espessura da capa.
/// </summary>
public static class CorteElastico
{
    public const string Nome = "corte_elastico";

    // Não há coluna no banco para estes três valores: são os do protótipo (modelo.elastico), em milímetros.
    public const decimal IlhosMm = 15m;
    public const decimal SobraParaPrenderMm = 15m;
    public const decimal TensaoMm = 30m;

    public static decimal GrossuraMm(ContextoFormula c) => c.Folhas * c.EspessuraFolhaMm + 2 * c.EspessuraCapaMm;

    public static decimal Mm(ContextoFormula c) =>
        c.AlturaCapaMm + 2 * GrossuraMm(c) + 2 * IlhosMm + 2 * SobraParaPrenderMm - TensaoMm;

    /// <summary>O insumo elástico é contado em metros.</summary>
    public static decimal Metros(ContextoFormula c) => Mm(c) / 1000m;
}
