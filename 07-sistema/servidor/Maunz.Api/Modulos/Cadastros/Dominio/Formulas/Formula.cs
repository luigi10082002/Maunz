namespace Maunz.Api.Modulos.Cadastros.Dominio.Formulas;

/// <summary>Medidas do modelo que as fórmulas podem usar, todas em milímetros (folhas em unidades).</summary>
public sealed record ContextoFormula(decimal AlturaCapaMm, int Folhas, decimal EspessuraFolhaMm, decimal EspessuraCapaMm);

/// <summary>Fórmula nomeada do sistema. A ficha guarda só o nome; o resultado sai na <see cref="Unidade"/> do insumo.</summary>
public sealed record Formula(string Nome, string NomeLegivel, UnidadeMedida Unidade, Func<ContextoFormula, decimal> Calcular);

/// <summary>As fórmulas que a ficha técnica aceita. Nunca é texto avaliado: só o que está nesta lista.</summary>
public static class Formulas
{
    public static readonly IReadOnlyDictionary<string, Formula> Registro = new Dictionary<string, Formula>
    {
        [CorteElastico.Nome] = new(CorteElastico.Nome, "Corte do elástico", UnidadeMedida.M, CorteElastico.Metros),
    };

    /// <summary>Os nomes válidos, em ordem, para a mensagem de erro.</summary>
    public static string Lista => string.Join(", ", Registro.Keys.Order());
}
