using System.Text.Json.Serialization;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>Um texto da capa, como no Apêndice B. A ordem da lista é a ordem das camadas.</summary>
public sealed record TextoGravado(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("tipo")] string Tipo,
    [property: JsonPropertyName("face")] string Face,
    [property: JsonPropertyName("conteudo")] string Conteudo,
    [property: JsonPropertyName("fonte")] string Fonte,
    [property: JsonPropertyName("tamanho_mm")] decimal TamanhoMm,
    [property: JsonPropertyName("cores")] CoresGravadas Cores,
    [property: JsonPropertyName("giro")] decimal Giro,
    [property: JsonPropertyName("posicao")] PosicaoGravada Posicao,
    [property: JsonPropertyName("caixa")] CaixaGravada? Caixa,
    [property: JsonPropertyName("estilo")] EstiloGravado Estilo,
    [property: JsonPropertyName("alinhar")] string Alinhar,
    [property: JsonPropertyName("espacamento")] EspacamentoGravado Espacamento,
    [property: JsonPropertyName("efeito")] string Efeito,
    [property: JsonPropertyName("opacidade")] decimal Opacidade)
{
    [JsonIgnore]
    public bool Vazio => string.IsNullOrWhiteSpace(Conteudo);

    public static FacePeca? LerFace(string face) => face switch { "frente" => FacePeca.Frente, "verso" => FacePeca.Verso, _ => null };
}

/// <summary><c>Letra</c> nula é cor automática; <c>Fundo</c> nulo, sem fundo.</summary>
public sealed record CoresGravadas([property: JsonPropertyName("letra")] string? Letra, [property: JsonPropertyName("fundo")] string? Fundo);

/// <summary>
/// <c>auto</c>; <c>grade</c> (coluna e linha de 0 a 2); ou <c>livre</c>. <c>x_mm</c> e <c>y_mm</c> são o centro, a partir do canto
/// superior esquerdo da face: obrigatórios na livre; nas outras, onde a tela pôs o texto, para a ficha.
/// </summary>
public sealed record PosicaoGravada(
    [property: JsonPropertyName("tipo")] string Tipo,
    [property: JsonPropertyName("x_mm"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? XMm = null,
    [property: JsonPropertyName("y_mm"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? YMm = null,
    [property: JsonPropertyName("coluna"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Coluna = null,
    [property: JsonPropertyName("linha"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Linha = null);

/// <summary>Tamanho do texto na tela, com o fundo e antes do giro. Quem mede é o navegador, que tem as fontes.</summary>
public sealed record CaixaGravada([property: JsonPropertyName("largura_mm")] decimal LarguraMm, [property: JsonPropertyName("altura_mm")] decimal AlturaMm);

public sealed record EstiloGravado(
    [property: JsonPropertyName("negrito")] bool Negrito,
    [property: JsonPropertyName("italico")] bool Italico,
    [property: JsonPropertyName("sublinhado")] bool Sublinhado,
    [property: JsonPropertyName("maiusculas")] bool Maiusculas);

/// <summary>Proporcional ao tamanho da letra.</summary>
public sealed record EspacamentoGravado([property: JsonPropertyName("letras")] decimal Letras, [property: JsonPropertyName("linhas")] decimal Linhas);

/// <summary>Regras dos textos da capa, as mesmas do protótipo, com os limites da área de texto do catálogo.</summary>
public static class TextosDaCapa
{
    private const int LimiteDeCaracteres = 60;
    private const decimal TamanhoMinimoMm = 4m, TamanhoMaximoMm = 60m;
    /// <summary>Faixa do elástico, medida da borda oposta ao wire-o na frente (e espelhada no verso).</summary>
    private const decimal MargemDoElasticoMm = 21m;
    private const double FolgaMm = 0.5;

    private static readonly string[] CoresDaLetra = ["#1d1d20", "#ffffff", "#7c2340", "#d0527a", "#24508f", "#2f6b46", "#b97a1a"];
    private static readonly string[] CoresDoFundo = ["#fffdf8", "#f3e3c3", "#f4cfd8", "#cfe0f2", "#d3e5d2", "#1d1d20"];

    public static void Conferir(CatalogoDoModelo catalogo, IReadOnlyList<TextoGravado> textos, bool comElastico, List<ErroCampo> erros)
    {
        var porFace = new Dictionary<FacePeca, int>();
        for (var i = 0; i < textos.Count; i++)
        {
            var t = textos[i];
            if (t.Vazio) continue;
            var campo = $"personalizacao.itens[{i}]";
            void Erro(string nome, string mensagem) => erros.Add(new($"{campo}.{nome}", mensagem));

            if (t.Tipo != "texto") { Erro("tipo", "Só textos são aceitos aqui."); continue; }
            if (TextoGravado.LerFace(t.Face) is not { } face) { Erro("face", "Escolha frente ou verso."); continue; }
            var area = catalogo.Areas.FirstOrDefault(a => a.Face == face && a.Tipo == TipoArea.Texto);
            if (area is null) { Erro("face", $"Este modelo não aceita texto {(face == FacePeca.Frente ? "na frente" : "no verso")}."); continue; }

            var quantidade = porFace[face] = porFace.GetValueOrDefault(face) + 1;
            if (quantidade > area.QuantidadeMaxima) erros.Add(new(campo, $"Esta face leva até {area.QuantidadeMaxima} textos."));

            ConferirLetra(catalogo, area, t, Erro);
            ConferirEstilo(t, Erro);
            ConferirPosicao(catalogo.Modelo, area, t, comElastico, Erro);
        }
    }

    private static void ConferirLetra(CatalogoDoModelo catalogo, AreaPersonalizavel area, TextoGravado t, Action<string, string> erro)
    {
        if (t.Id.Length > 40 || t.Id.Any(char.IsControl)) erro("id", "Identificação inválida.");
        var limite = area.LimiteCaracteres ?? LimiteDeCaracteres;
        if (t.Conteudo.Length > limite) erro("conteudo", $"O texto passa de {limite} letras.");
        else if (t.Conteudo.Any(c => char.IsControl(c) && c != '\n')) erro("conteudo", "O texto tem um caractere que não pode ser impresso.");

        if (!Guid.TryParse(t.Fonte, out var fonte) || !(catalogo.Fontes ?? []).Any(f => f.AreaId == area.Id && f.FonteId == fonte)) erro("fonte", "Esta fonte não está disponível neste modelo.");

        var (minimo, maximo) = (area.TamanhoMinMm ?? TamanhoMinimoMm, area.TamanhoMaxMm ?? TamanhoMaximoMm);
        if (t.TamanhoMm < minimo || t.TamanhoMm > maximo) erro("tamanhoMm", $"O tamanho da letra vai de {minimo:0.#} a {maximo:0.#} mm.");

        if (!CorAceita(t.Cores.Letra, CoresDaLetra, area.CorLivre)) erro("cores.letra", "Escolha uma das cores da lista.");
        if (!CorAceita(t.Cores.Fundo, CoresDoFundo, area.CorLivre)) erro("cores.fundo", "Escolha uma das cores da lista.");
    }

    private static bool CorAceita(string? cor, string[] paleta, bool livre) => cor is null
        || paleta.Contains(cor, StringComparer.OrdinalIgnoreCase)
        || (livre && cor.Length == 7 && cor[0] == '#' && cor.Skip(1).All(char.IsAsciiHexDigit));

    private static void ConferirEstilo(TextoGravado t, Action<string, string> erro)
    {
        if (t.Giro is < -180m or > 180m) erro("giro", "O giro vai de -180 a 180 graus.");
        if (t.Alinhar is not ("esquerda" or "centro" or "direita")) erro("alinhar", "Use esquerda, centro ou direita.");
        if (t.Efeito is not ("nenhum" or "sombra" or "contorno")) erro("efeito", "Use nenhum, sombra ou contorno.");
        if (t.Opacidade is < 0.1m or > 1m) erro("opacidade", "A opacidade vai de 0,1 a 1.");
        if (t.Espacamento.Letras is < -0.05m or > 0.6m) erro("espacamento.letras", "O espaço entre letras vai de -0,05 a 0,6.");
        if (t.Espacamento.Linhas is < 0.8m or > 2.4m) erro("espacamento.linhas", "O espaço entre linhas vai de 0,8 a 2,4.");
    }

    /// <summary>A área de texto do catálogo, menos a faixa do elástico: bordas em mm a partir do canto superior esquerdo da face.</summary>
    public static (double X0, double X1, double Y0, double Y1) AreaSegura(FacePeca face, decimal xMm, decimal yMm, decimal larguraMm,
        decimal alturaMm, decimal larguraCapaMm, bool comElastico)
    {
        double x0 = (double)xMm, x1 = x0 + (double)larguraMm, y0 = (double)yMm, y1 = y0 + (double)alturaMm;
        if (comElastico)
        {
            if (face == FacePeca.Frente) x1 = Math.Min(x1, (double)(larguraCapaMm - MargemDoElasticoMm));
            else x0 = Math.Max(x0, (double)MargemDoElasticoMm);
        }
        return (x0, x1, y0, y1);
    }

    /// <summary>A caixa girada precisa caber na área segura: a do catálogo, menos a faixa do elástico.</summary>
    private static void ConferirPosicao(Modelo modelo, AreaPersonalizavel area, TextoGravado t, bool comElastico, Action<string, string> erro)
    {
        var p = t.Posicao;
        var posicaoValida = p.Tipo switch
        {
            "auto" => true,
            "grade" => p is { Coluna: >= 0 and <= 2, Linha: >= 0 and <= 2 },
            "livre" => p is { XMm: not null, YMm: not null },
            _ => false,
        };
        if (!posicaoValida) { erro("posicao", "Posição inválida."); return; }
        if (p.Tipo == "livre" && !area.PosicaoLivre) { erro("posicao", "Neste modelo o texto não pode ser movido livremente."); return; }
        if (t.Caixa is not { LarguraMm: > 0m, AlturaMm: > 0m } caixa) { erro("caixa", "Informe a largura e a altura do texto."); return; }

        var (x0, x1, y0, y1) = AreaSegura(area.Face, area.XMm, area.YMm, area.LarguraMm, area.AlturaMm, modelo.LarguraCapaMm, comElastico);
        var rad = (double)t.Giro * Math.PI / 180;
        double cos = Math.Abs(Math.Cos(rad)), sen = Math.Abs(Math.Sin(rad)), w = (double)caixa.LarguraMm, h = (double)caixa.AlturaMm;
        double meiaLargura = (w * cos + h * sen) / 2, meiaAltura = (w * sen + h * cos) / 2;

        if (2 * meiaLargura > x1 - x0 + FolgaMm || 2 * meiaAltura > y1 - y0 + FolgaMm) erro("caixa", "O texto é maior que a área segura.");
        else if (p is { XMm: { } xMm, YMm: { } yMm })
        {
            double x = (double)xMm, y = (double)yMm;
            if (x - meiaLargura < x0 - FolgaMm || x + meiaLargura > x1 + FolgaMm || y - meiaAltura < y0 - FolgaMm || y + meiaAltura > y1 + FolgaMm)
                erro("posicao", "O texto sai da área segura.");
        }
    }
}
