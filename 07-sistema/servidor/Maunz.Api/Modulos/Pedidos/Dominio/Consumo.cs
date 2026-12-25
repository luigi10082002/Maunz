using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;

namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>Quanto de cada insumo um item gasta, pela ficha técnica vigente no aceite (RN39). Função pura.</summary>
public static class Consumo
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Total do item (já vezes a quantidade), com as linhas do mesmo insumo somadas e 3 casas.
    /// Entra a linha base e a da opção escolhida; as medidas das fórmulas são as copiadas no item.
    /// </summary>
    public static IReadOnlyDictionary<Guid, decimal> Do(ItemVersao item, IEnumerable<FichaTecnicaItem> ficha)
    {
        var copia = JsonSerializer.Deserialize<CopiaModelo>(item.ModeloCopia, Json)!;
        var contexto = new ContextoFormula(copia.Medidas.AlturaCapaMm, copia.Medidas.Folhas, copia.Papel.EspessuraFolhaMm, copia.Medidas.EspessuraCapaMm);
        var escolhidas = item.Opcoes.Select(o => o.OpcaoId).ToHashSet();
        return ficha
            .Where(l => l.Origem == OrigemConsumo.Base || (l.OpcaoId is { } opcao && escolhidas.Contains(opcao)))
            .GroupBy(l => l.InsumoId, l => l.TipoConsumo == TipoConsumo.Fixo ? l.Quantidade!.Value : Formulas.Registro[l.Formula!].Calcular(contexto))
            .Select(g => (Insumo: g.Key, Quantidade: Math.Round(g.Sum() * item.Quantidade, 3, MidpointRounding.AwayFromZero)))
            .Where(x => x.Quantidade > 0)
            .ToDictionary(x => x.Insumo, x => x.Quantidade);
    }
}
