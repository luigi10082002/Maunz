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
    [property: JsonPropertyName("fundos"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] FundosGravados? Fundos = null,
    [property: JsonPropertyName("itens"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<TextoGravado>? Itens = null)
{
    public static PersonalizacaoGravada Ler(string json) => JsonSerializer.Deserialize<PersonalizacaoGravada>(json)!;

    public string Escrever() => JsonSerializer.Serialize(this);

    /// <summary>As faces com foto.</summary>
    public IEnumerable<(FacePeca Face, FundoGravado Fundo)> PorFace()
    {
        if (Fundos?.Frente is { } frente) yield return (FacePeca.Frente, frente);
        if (Fundos?.Verso is { } verso) yield return (FacePeca.Verso, verso);
    }

    /// <summary>Só as fotos e os textos das faces aceitas.</summary>
    public PersonalizacaoGravada SoNasFaces(Func<FacePeca, TipoArea, bool> aceita)
    {
        var frente = aceita(FacePeca.Frente, TipoArea.Imagem) ? Fundos?.Frente : null;
        var verso = aceita(FacePeca.Verso, TipoArea.Imagem) ? Fundos?.Verso : null;
        var textos = Itens?.Where(t => TextoGravado.LerFace(t.Face) is { } face && aceita(face, TipoArea.Texto)).ToList();
        return this with { Fundos = frente is null && verso is null ? null : new(frente, verso), Itens = textos is { Count: > 0 } ? textos : null };
    }

    /// <summary>Sem os textos vazios, que não são guardados.</summary>
    public PersonalizacaoGravada SemTextosVazios()
    {
        var textos = Itens?.Where(t => !t.Vazio).ToList();
        return this with { Itens = textos is { Count: > 0 } ? textos : null };
    }

    /// <summary>A igualdade do registro compara a lista de textos por referência.</summary>
    public bool MesmoConteudo(PersonalizacaoGravada outra) =>
        this with { Itens = null } == outra with { Itens = null } && (Itens ?? []).SequenceEqual(outra.Itens ?? []);

    public IEnumerable<Guid> ArquivoIds() => PorFace().Select(f => f.Fundo.ArquivoId).Distinct();
}
