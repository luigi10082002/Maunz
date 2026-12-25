using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Maunz.Api.Modulos.Cadastros.Dominio;

/// <summary>
/// Formato de <c>opcao.valor</c> para as partes que o 3D entende, pelo código da parte. O que se grava é sempre um objeto;
/// no cadastro também vale a forma curta (só a cor, só a palavra, só a medida). Parte com outro código aceita qualquer valor.
/// </summary>
public static partial class ValorOpcao
{
    private sealed record Formato(string Curto, string[] Chaves, string Esperado);

    private static readonly Formato Cor = new("cor", ["cor", "clara", "viva"], "Escolha a cor no seletor.");
    private static readonly Formato Adicional = new("cor", ["cor", "presente"], "Escolha a cor no seletor, ou escreva \"com\" ou \"sem\".");
    private static readonly Formato Wireo = new("diametroMm", ["diametroMm", "cor"], "Escreva a grossura do arame em milímetros.");
    private static readonly Formato Miolo = new("pauta", ["pauta", "gramatura", "folhaMm"], "Escreva \"pautado\" ou \"liso\".");
    private static readonly string[] Estampas = ["ramos", "flores", "poa", "listras", "lisa"];

    private static readonly Dictionary<string, Formato> Formatos = new(StringComparer.OrdinalIgnoreCase)
    {
        ["capa"] = Cor,
        ["cor"] = Cor,
        ["estampa"] = new("estampa", ["estampa"], "Escreva uma destas estampas: ramos, flores, poa, listras ou lisa."),
        ["impressao"] = new("impressao", ["impressao"], "Escreva \"colorida\" ou \"pb\"."),
        ["acabamento"] = new("acabamento", ["acabamento"], "Escreva \"brilho\" ou \"fosco\"."),
        ["glossy"] = new("glossy", ["glossy"], "Escreva \"com\" ou \"sem\"."),
        ["miolo"] = Miolo,
        ["pauta"] = new("pauta", ["pauta"], "Escreva \"pautado\" ou \"liso\"."),
        ["wireo"] = Wireo,
        ["wire-o"] = Wireo,
        ["elastico"] = Adicional,
        ["tag"] = Adicional,
        ["tassel"] = Adicional,
        ["ponteiras"] = Adicional,
        ["letra"] = Adicional,
    };

    [GeneratedRegex("^#([0-9a-f]{3}){1,2}$", RegexOptions.IgnoreCase)]
    private static partial Regex CorHex();

    /// <summary>
    /// O valor como deve ser gravado. Falso quando a parte é das que o 3D entende e o valor não diz o que ela precisa;
    /// <paramref name="esperado"/> diz ao papeleiro o que fazer.
    /// </summary>
    public static bool Normalizar(string codigoDaParte, JsonElement valor, out string json, out string esperado)
    {
        json = valor.GetRawText();
        esperado = "";
        if (!Formatos.TryGetValue(codigoDaParte, out var formato)) return true;
        esperado = formato.Esperado;

        var objeto = valor.ValueKind == JsonValueKind.Object
            ? JsonNode.Parse(json)!.AsObject()
            : DaFormaCurta(formato, valor);
        if (objeto is null || objeto.Count == 0 || objeto.Any(c => !formato.Chaves.Contains(c.Key) || !Vale(c.Key, c.Value))) return false;
        json = objeto.ToJsonString();
        return true;
    }

    private static JsonObject? DaFormaCurta(Formato formato, JsonElement valor)
    {
        if (valor.ValueKind == JsonValueKind.Number) return formato.Curto == "diametroMm" ? Um(formato.Curto, valor.GetDecimal()) : null;
        if (valor.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return formato == Adicional ? Um("presente", valor.GetBoolean()) : formato.Curto == "glossy" ? Um("glossy", valor.GetBoolean()) : null;
        if (valor.ValueKind != JsonValueKind.String) return null;

        var texto = valor.GetString()!.Trim();
        if (formato.Curto == "diametroMm")
            return decimal.TryParse(texto.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var mm) ? Um(formato.Curto, mm) : null;
        var palavra = texto.ToLowerInvariant();
        if (palavra is "com" or "sem" && (formato == Adicional || formato.Curto == "glossy"))
            return Um(formato == Adicional ? "presente" : "glossy", palavra == "com");
        return Um(formato.Curto, formato.Curto == "cor" ? texto : palavra);
    }

    private static JsonObject Um(string chave, JsonNode valor) => new() { [chave] = valor };

    private static bool Vale(string chave, JsonNode? valor) => chave switch
    {
        "cor" or "clara" or "viva" => Texto(valor) is { } t && CorHex().IsMatch(t),
        "estampa" => Estampas.Contains(Texto(valor)),
        "impressao" => Texto(valor) is "colorida" or "pb",
        "acabamento" => Texto(valor) is "brilho" or "fosco",
        "pauta" => Texto(valor) is "pautado" or "liso",
        "glossy" or "presente" => valor?.GetValueKind() is JsonValueKind.True or JsonValueKind.False,
        "diametroMm" => Numero(valor) is > 0 and <= 100,
        "folhaMm" => Numero(valor) is > 0 and < 1,
        "gramatura" => Numero(valor) is { } g && g is > 0 and <= 1000 && g == decimal.Truncate(g),
        _ => false,
    };

    private static string? Texto(JsonNode? no) => no?.GetValueKind() == JsonValueKind.String ? no.GetValue<string>() : null;

    private static decimal? Numero(JsonNode? no) =>
        no?.GetValueKind() == JsonValueKind.Number && decimal.TryParse(no.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;
}
