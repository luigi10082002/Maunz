using System.Text.Json;
using System.Text.Json.Serialization;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>Foto de fundo de uma face, como no Apêndice B.</summary>
public sealed record FundoGravado(
    [property: JsonPropertyName("arquivo_id")] Guid ArquivoId,
    [property: JsonPropertyName("zoom")] decimal Zoom,
    [property: JsonPropertyName("x")] decimal X,
    [property: JsonPropertyName("y")] decimal Y,
    [property: JsonPropertyName("cobrir")] bool Cobrir);

public sealed record FundosGravados(
    [property: JsonPropertyName("frente")] FundoGravado? Frente,
    [property: JsonPropertyName("verso")] FundoGravado? Verso);

/// <summary>O que vai em <c>item_versao.personalizacao</c> (Apêndice B usa nomes com sublinhado).</summary>
public sealed record PersonalizacaoGravada(
    [property: JsonPropertyName("versao_formato")] int VersaoFormato,
    [property: JsonPropertyName("quero_algo_diferente"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? QueroAlgoDiferente,
    [property: JsonPropertyName("fundos"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FundosGravados? Fundos = null)
{
    public static PersonalizacaoGravada Ler(string json) => JsonSerializer.Deserialize<PersonalizacaoGravada>(json)!;

    public string Escrever() => JsonSerializer.Serialize(this);

    /// <summary>As faces com foto.</summary>
    public IEnumerable<(FacePeca Face, FundoGravado Fundo)> PorFace()
    {
        if (Fundos?.Frente is { } frente) yield return (FacePeca.Frente, frente);
        if (Fundos?.Verso is { } verso) yield return (FacePeca.Verso, verso);
    }

    /// <summary>Só as fotos das faces aceitas.</summary>
    public PersonalizacaoGravada SoNasFaces(Func<FacePeca, bool> aceita)
    {
        var frente = aceita(FacePeca.Frente) ? Fundos?.Frente : null;
        var verso = aceita(FacePeca.Verso) ? Fundos?.Verso : null;
        return this with { Fundos = frente is null && verso is null ? null : new(frente, verso) };
    }

    public IEnumerable<Guid> ArquivoIds() => PorFace().Select(f => f.Fundo.ArquivoId).Distinct();
}
