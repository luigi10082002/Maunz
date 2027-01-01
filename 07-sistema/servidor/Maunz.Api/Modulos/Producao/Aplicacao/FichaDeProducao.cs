using System.Globalization;
using System.Text;
using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using NetVips;
using Image = NetVips.Image;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Maunz.Api.Modulos.Producao.Aplicacao;

/// <summary>
/// O que a ficha mostra, já lido do banco. <c>Partes</c>: nome por modelo e código; <c>Fontes</c>: nome pelo id;
/// <c>Fotos</c>: só as que ainda existem, reduzidas.
/// </summary>
public sealed record DadosDaFicha(int Numero, short Versao, IReadOnlyList<ItemVersao> Itens,
    IReadOnlyDictionary<(Guid Modelo, string Codigo), string> Partes, IReadOnlyDictionary<string, string> Fontes,
    IReadOnlyDictionary<Guid, byte[]> Fotos);

/// <summary>
/// Ficha de produção em PDF, gerada na hora e não guardada (RN89). Tudo o que o cliente escreveu entra por <c>Text</c>,
/// que não interpreta marcação; a miniatura em SVG leva só números.
/// </summary>
public static class FichaDeProducao
{
    private const int LadoDaFotoPx = 600;
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");
    private static readonly string[] PartesAdicionais = ["elastico", "tag", "tassel", "ponteiras", "letra"];

    /// <summary>A versão de tela reduzida, em JPEG: uma foto grande não entra inteira no PDF.</summary>
    public static async Task<byte[]> MiniaturaAsync(Stream foto, CancellationToken ct)
    {
        using var conteudo = new MemoryStream();
        await foto.CopyToAsync(conteudo, ct);
        using var reduzida = Image.ThumbnailBuffer(conteudo.ToArray(), LadoDaFotoPx, height: LadoDaFotoPx, size: Enums.Size.Down);
        using var opaca = reduzida.HasAlpha() ? reduzida.Flatten(background: [255, 255, 255]) : reduzida.Copy();
        return opaca.JpegsaveBuffer(q: 80);
    }

    public static byte[] Gerar(DadosDaFicha dados) => Document.Create(documento => documento.Page(pagina =>
    {
        pagina.Size(PageSizes.A4);
        pagina.Margin(15, Unit.Millimetre);
        pagina.DefaultTextStyle(estilo => estilo.FontSize(10));
        pagina.Header().PaddingBottom(8).Text($"Ficha de produção · Pedido nº {dados.Numero}").FontSize(16).Bold();
        pagina.Content().Column(coluna =>
        {
            coluna.Spacing(14);
            for (var n = 0; n < dados.Itens.Count; n++)
            {
                var item = dados.Itens[n];
                var ordem = n + 1;
                coluna.Item().Column(peca => Item(peca, dados, item, ordem));
            }
        });
        pagina.Footer().AlignCenter().Text(texto =>
        {
            texto.Span($"Pedido nº {dados.Numero} · versão {dados.Versao} · página ");
            texto.CurrentPageNumber();
            texto.Span(" de ");
            texto.TotalPages();
        });
    })).GeneratePdf();

    private static void Item(ColumnDescriptor coluna, DadosDaFicha dados, ItemVersao item, int ordem)
    {
        var copia = JsonSerializer.Deserialize<CopiaModelo>(item.ModeloCopia, JsonSerializerOptions.Web)!;
        var medidas = copia.Medidas;
        var personalizacao = PersonalizacaoGravada.Ler(item.Personalizacao);
        coluna.Spacing(3);
        coluna.Item().BorderBottom(1).Text($"Item {ordem}: {copia.Nome} · quantidade {item.Quantidade}").FontSize(12).Bold();
        coluna.Item().Text($"Capa {Mm(medidas.LarguraCapaMm)} × {Mm(medidas.AlturaCapaMm)} mm · miolo {Mm(medidas.LarguraMioloMm)} × "
            + $"{Mm(medidas.AlturaMioloMm)} mm · {medidas.Folhas} folhas de {copia.Papel.Nome} ({Mm(copia.Papel.EspessuraFolhaMm)} mm cada)");
        coluna.Item().Text($"Grossura: {Mm(item.GrossuraMm)} mm");
        var wireo = item.Opcoes.FirstOrDefault(o => EhWireo(o.ParteCodigo));
        coluna.Item().Text($"Wire-o: {(wireo is null ? "" : wireo.NomeOpcao + " · ")}comprimento {Mm(medidas.ComprimentoWireoMm)} mm");
        coluna.Item().Text(item.CorteElasticoMm is { } corte
            ? $"Corte do elástico: {Mm(corte)} mm ({Mm(corte / 10)} cm)"
            : "Sem elástico para cortar");

        Escolhas(coluna, "Adicionais", dados, item, item.Opcoes.Where(o => EhAdicional(o.ParteCodigo)));
        Escolhas(coluna, "Opções", dados, item, item.Opcoes.Where(o => !EhAdicional(o.ParteCodigo) && !EhWireo(o.ParteCodigo)));
        if (personalizacao.QueroAlgoDiferente is { } pedido)
        {
            coluna.Item().Text("Pedido especial").Bold();
            coluna.Item().Text(pedido);
        }

        var textos = personalizacao.Itens ?? [];
        coluna.Item().PaddingTop(4).ShowEntire().Column(faces =>
        {
            faces.Item().Text("Faces (verso à esquerda, frente à direita)").Bold();
            faces.Item().Width(120, Unit.Millimetre).Svg(Faces(copia, textos, personalizacao, item.CorteElasticoMm is not null));
        });

        for (var i = 0; i < textos.Count; i++)
        {
            var t = textos[i];
            var numero = i + 1;
            coluna.Item().ShowEntire().PaddingTop(2).Column(texto =>
            {
                texto.Item().Text($"Texto {numero} · {t.Face} · fonte {(dados.Fontes.GetValueOrDefault(t.Fonte) ?? "não cadastrada")} · "
                    + $"{Mm(t.TamanhoMm)} mm · letra {t.Cores.Letra ?? "automática"} · fundo {t.Cores.Fundo ?? "nenhum"}").Bold();
                texto.Item().Text(t.Conteudo);
                texto.Item().Text($"Posição: {Posicao(t)} · giro {Mm(t.Giro)}°{Caixa(t)}");
                texto.Item().Text(Estilo(t));
            });
        }

        foreach (var (face, fundo) in personalizacao.PorFace())
        {
            var nome = face == FacePeca.Frente ? "frente" : "verso";
            coluna.Item().ShowEntire().PaddingTop(4).Column(foto =>
            {
                foto.Item().Text($"Foto {(face == FacePeca.Frente ? "da frente" : "do verso")} · zoom {Mm(fundo.Zoom)} · posição x {Mm(fundo.X)}, "
                    + $"y {Mm(fundo.Y)} · {(fundo.Cobrir ? "ocupa a face toda" : "não ocupa a face toda")}").Bold();
                if (dados.Fotos.TryGetValue(fundo.ArquivoId, out var imagem))
                    foto.Item().Width(50, Unit.Millimetre).Height(50, Unit.Millimetre).Image(imagem).FitArea();
                else
                    foto.Item().Text($"Aviso: a foto do {(face == FacePeca.Frente ? "lado da " : "")}{nome} não está mais guardada; "
                        + "a ficha saiu sem a imagem.").FontColor(Colors.Red.Darken2);
            });
        }
    }

    private static void Escolhas(ColumnDescriptor coluna, string titulo, DadosDaFicha dados, ItemVersao item, IEnumerable<ItemOpcao> escolhas)
    {
        var linhas = escolhas.OrderBy(o => o.ParteCodigo, StringComparer.Ordinal)
            .Select(o => $"{dados.Partes.GetValueOrDefault((item.ModeloId, o.ParteCodigo)) ?? o.ParteCodigo}: {o.NomeOpcao}").ToList();
        if (linhas.Count > 0) coluna.Item().Text($"{titulo}: {string.Join(" · ", linhas)}");
    }

    private static bool EhWireo(string parte) => parte.ToLowerInvariant() is "wireo" or "wire-o";

    private static bool EhAdicional(string parte) => PartesAdicionais.Contains(parte, StringComparer.OrdinalIgnoreCase);

    private static string Posicao(TextoGravado t) => t.Posicao switch
    {
        { Tipo: "livre", XMm: { } x, YMm: { } y } => $"centro em x {Mm(x)} mm, y {Mm(y)} mm (do canto superior esquerdo da face)",
        { Tipo: "grade", Coluna: { } c, Linha: { } l } => $"grade, coluna {c + 1} e linha {l + 1} de 3{CentroInformado(t)}",
        { XMm: { }, YMm: { } } => $"automática{CentroInformado(t)}",
        _ => "automática (o desenho só indica o centro; conferir com a prévia)",
    };

    private static string CentroInformado(TextoGravado t) =>
        t.Posicao is { XMm: { } x, YMm: { } y } ? $", centro em x {Mm(x)} mm, y {Mm(y)} mm (do canto superior esquerdo da face)" : "";

    private static string Caixa(TextoGravado t) => t.Caixa is { } c ? $" · caixa {Mm(c.LarguraMm)} × {Mm(c.AlturaMm)} mm" : "";

    private static string Estilo(TextoGravado t)
    {
        string?[] marcas =
        [
            t.Estilo.Negrito ? "negrito" : null, t.Estilo.Italico ? "itálico" : null, t.Estilo.Sublinhado ? "sublinhado" : null,
            t.Estilo.Maiusculas ? "maiúsculas" : null,
        ];
        var estilo = string.Join(", ", marcas.OfType<string>());
        return $"Estilo: {(estilo.Length == 0 ? "normal" : estilo)} · alinhado: {t.Alinhar} · efeito: {t.Efeito} · opacidade {Mm(t.Opacidade * 100)}% · "
            + $"espaço entre letras {Mm(t.Espacamento.Letras)}, entre linhas {Mm(t.Espacamento.Linhas)}";
    }

    /// <summary>
    /// As duas capas abertas, em milímetros: wire-o no meio, faixa do elástico nas bordas, área da foto e a caixa de cada texto,
    /// com o número dele. Posição automática que a tela não informou sai tracejada no centro.
    /// </summary>
    private static string Faces(CopiaModelo copia, IReadOnlyList<TextoGravado> textos, PersonalizacaoGravada personalizacao, bool comElastico)
    {
        const double vao = 10;
        double largura = (double)copia.Medidas.LarguraCapaMm, altura = (double)copia.Medidas.AlturaCapaMm;
        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"-1 -1 {2 * largura + vao + 2} {altura + 2}\">");
        void Retangulo(double x, double y, double w, double h, string estilo) =>
            svg.Append(CultureInfo.InvariantCulture, $"<rect x=\"{x}\" y=\"{y}\" width=\"{w}\" height=\"{h}\" {estilo}/>");

        foreach (var face in new[] { FacePeca.Verso, FacePeca.Frente })
        {
            var frente = face == FacePeca.Frente;
            var origem = frente ? largura + vao : 0;
            Retangulo(origem, 0, largura, altura, "fill=\"none\" stroke=\"#000000\" stroke-width=\"0.8\"");
            Retangulo(origem + (frente ? 0 : largura - 4), 0, 4, altura, "fill=\"#999999\"");
            if (comElastico) Retangulo(origem + (frente ? largura - 21 : 0), 0, 21, altura, "fill=\"#dddddd\"");
            if (personalizacao.PorFace().Any(f => f.Face == face)
                && copia.Areas.Where(a => a.Face == face && a.Tipo == TipoArea.Imagem).MaxBy(a => a.LarguraMm * a.AlturaMm) is { } imagem)
                Retangulo(origem + (double)imagem.XMm, (double)imagem.YMm, (double)imagem.LarguraMm, (double)imagem.AlturaMm,
                    "fill=\"none\" stroke=\"#2266aa\" stroke-width=\"1\" stroke-dasharray=\"6 3\"");
        }

        for (var i = 0; i < textos.Count; i++)
        {
            var t = textos[i];
            if (t.Caixa is not { } caixa || TextoGravado.LerFace(t.Face) is not { } face) continue;
            var (w, h) = ((double)caixa.LarguraMm, (double)caixa.AlturaMm);
            var (x, y) = Centro(copia, face, t, comElastico);
            x += face == FacePeca.Frente ? largura + vao : 0;
            var traco = t.Posicao is { Tipo: "auto", XMm: null } ? " stroke-dasharray=\"3 2\"" : "";
            svg.Append(CultureInfo.InvariantCulture, $"<g transform=\"rotate({t.Giro} {x} {y})\">");
            Retangulo(x - w / 2, y - h / 2, w, h, $"fill=\"none\" stroke=\"#aa2222\" stroke-width=\"0.8\"{traco}");
            svg.Append("</g>");
            svg.Append(CultureInfo.InvariantCulture,
                $"<text x=\"{x}\" y=\"{y + 4}\" font-family=\"Lato\" font-size=\"11\" text-anchor=\"middle\" fill=\"#aa2222\">{i + 1}</text>");
        }
        return svg.Append("</svg>").ToString();
    }

    private static (double X, double Y) Centro(CopiaModelo copia, FacePeca face, TextoGravado t, bool comElastico)
    {
        if (t.Posicao is { XMm: { } xMm, YMm: { } yMm }) return ((double)xMm, (double)yMm);
        var area = copia.Areas.FirstOrDefault(a => a.Face == face && a.Tipo == TipoArea.Texto);
        if (area is null) return ((double)copia.Medidas.LarguraCapaMm / 2, (double)copia.Medidas.AlturaCapaMm / 2);
        var (x0, x1, y0, y1) = TextosDaCapa.AreaSegura(face, area.XMm, area.YMm, area.LarguraMm, area.AlturaMm,
            copia.Medidas.LarguraCapaMm, comElastico);
        var (w, h) = ((double)t.Caixa!.LarguraMm, (double)t.Caixa.AlturaMm);
        // Na grade o texto encosta nas bordas da área, como na tela.
        var (coluna, linha) = t.Posicao is { Tipo: "grade", Coluna: { } c, Linha: { } l } ? (c, l) : (1, 1);
        return (x0 + w / 2 + (x1 - x0 - w) * coluna / 2, y0 + h / 2 + (y1 - y0 - h) * linha / 2);
    }

    private static string Mm(decimal valor) => valor.ToString("0.##", PtBr);
}
