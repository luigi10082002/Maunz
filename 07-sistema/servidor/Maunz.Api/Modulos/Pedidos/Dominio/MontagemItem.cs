using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;

namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>
/// Tudo o que o catálogo diz sobre um modelo, carregado pelo chamador.
/// <c>FichaVigente</c> são os itens da ficha técnica vigente; vazia quando o modelo não tem uma.
/// </summary>
public sealed record CatalogoDoModelo(Modelo Modelo, Papel Papel, IReadOnlyList<Parte> Partes, IReadOnlyList<Opcao> Opcoes,
    IReadOnlyList<AreaPersonalizavel> Areas, IReadOnlyList<Incompatibilidade> Incompatibilidades, IReadOnlyList<Dependencia> Dependencias,
    IReadOnlyList<FichaTecnicaItem> FichaVigente, IReadOnlyList<FonteDaArea>? Fontes = null);

public sealed record FonteDaArea(Guid AreaId, Guid FonteId);

/// <summary>Medidas, papel, preço e limites copiados para o item.</summary>
public sealed record CopiaModelo(string Nome, string TipoPeca, string Encadernacao, decimal PrecoBase, MedidasModelo Medidas, CopiaPapel Papel, IReadOnlyList<CopiaArea> Areas);

public sealed record CopiaPapel(string Nome, short Gramatura, decimal EspessuraFolhaMm);

public sealed record CopiaArea(string ParteCodigo, FacePeca Face, TipoArea Tipo, decimal XMm, decimal YMm, decimal LarguraMm, decimal AlturaMm,
    bool PosicaoLivre, bool CorLivre, short QuantidadeMaxima, short? LimiteCaracteres, decimal? TamanhoMinMm, decimal? TamanhoMaxMm);

/// <summary>
/// Cria o item a partir do catálogo e das opções escolhidas. Preço, grossura e corte são calculados aqui:
/// nada disso vem de fora (CA84).
/// </summary>
public static class MontagemItem
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static (ItemVersao? Item, IReadOnlyList<ErroCampo> Erros) Montar(CatalogoDoModelo catalogo, short sequencia, short quantidade,
        IReadOnlyCollection<Guid> opcoesEscolhidas, string personalizacao = "{}")
    {
        var erros = new List<ErroCampo>();
        if (quantidade < 1) erros.Add(new("quantidade", "A quantidade deve ser ao menos 1."));
        var escolhas = Escolher(catalogo, opcoesEscolhidas, erros);
        erros.AddRange(CombinacoesModelo.ValidarEscolhas(escolhas.Select(e => e.Opcao.Id).ToHashSet(),
            [.. catalogo.Incompatibilidades.Select(i => new IncompatibilidadeProposta(i.OpcaoAId, i.OpcaoBId, i.Mensagem))],
            [.. catalogo.Dependencias.Select(d => new DependenciaProposta(d.OpcaoId, d.RequerOpcaoId))]));
        var lida = PersonalizacaoGravada.Ler(personalizacao);
        ConferirFundos(catalogo, lida, erros);
        var comElastico = TemElastico(catalogo.FichaVigente, escolhas.Select(e => e.Opcao.Id).ToHashSet());
        TextosDaCapa.Conferir(catalogo, lida.Itens ?? [], comElastico, erros);
        if (erros.Count > 0) return (null, erros);

        var modelo = catalogo.Modelo;
        var papel = PapelEscolhido(catalogo, escolhas);
        var contexto = new ContextoFormula(modelo.AlturaCapaMm, modelo.Folhas, papel.EspessuraFolhaMm, modelo.EspessuraCapaMm);
        decimal? corte = comElastico
            ? Math.Round(CorteElastico.Mm(contexto), 1, MidpointRounding.AwayFromZero)
            : null;

        return (new ItemVersao(modelo.Id, sequencia, quantidade, JsonSerializer.Serialize(Copiar(catalogo, papel), Json), lida.SemTextosVazios().Escrever(),
            Math.Round(CorteElastico.GrossuraMm(contexto), 2, MidpointRounding.AwayFromZero), corte,
            Precos.Unitario(modelo.PrecoBase, escolhas.Select(e => e.Opcao.Acrescimo)),
            escolhas.Select(e => new ItemOpcao(e.Parte.Codigo, e.Opcao.Id, e.Opcao.Nome, e.Opcao.Acrescimo, e.Opcao.Valor))), erros);
    }

    /// <summary>Foto de fundo só na face para a qual o modelo tem uma área de imagem, que dá o tamanho impresso.</summary>
    private static void ConferirFundos(CatalogoDoModelo catalogo, PersonalizacaoGravada personalizacao, List<ErroCampo> erros)
    {
        foreach (var (face, _) in personalizacao.PorFace())
            if (!catalogo.Areas.Any(a => a.Face == face && a.Tipo == TipoArea.Imagem))
                erros.Add(new($"personalizacao.fundos.{Nome(face)}", $"Este modelo não aceita foto de fundo {(face == FacePeca.Frente ? "na frente" : "no verso")}."));
    }

    private static string Nome(FacePeca face) => face == FacePeca.Frente ? "frente" : "verso";

    /// <summary>
    /// O papel do modelo, ou o da opção escolhida na parte "miolo" quando ela troca o papel (CA27):
    /// a grossura e o corte do elástico saem dele.
    /// </summary>
    private static CopiaPapel PapelEscolhido(CatalogoDoModelo catalogo, List<(Parte Parte, Opcao Opcao)> escolhas)
    {
        var padrao = new CopiaPapel(catalogo.Papel.Nome, catalogo.Papel.Gramatura, catalogo.Papel.EspessuraFolhaMm);
        var miolo = escolhas.FirstOrDefault(e => string.Equals(e.Parte.Codigo, "miolo", StringComparison.OrdinalIgnoreCase)).Opcao;
        if (miolo is null) return padrao;
        using var valor = JsonDocument.Parse(miolo.Valor);
        if (valor.RootElement.ValueKind != JsonValueKind.Object || !valor.RootElement.TryGetProperty("folhaMm", out var folha) || !folha.TryGetDecimal(out var mm))
            return padrao;
        var gramatura = valor.RootElement.TryGetProperty("gramatura", out var g) && g.TryGetInt16(out var lida) ? lida : padrao.Gramatura;
        return new(miolo.Nome, gramatura, mm);
    }

    /// <summary>A peça leva elástico quando a ficha o consome pela fórmula do corte: sempre (base) ou pela opção escolhida.</summary>
    private static bool TemElastico(IReadOnlyList<FichaTecnicaItem> ficha, HashSet<Guid> escolhidas) =>
        ficha.Any(i => i.Formula == CorteElastico.Nome && (i.Origem == OrigemConsumo.Base || (i.OpcaoId is { } opcao && escolhidas.Contains(opcao))));

    /// <summary>
    /// Uma opção ativa por parte, respeitando a permissão (RN01): parte fixa fica sempre com a opção padrão,
    /// e parte obrigatória não pode ficar sem escolha.
    /// </summary>
    private static List<(Parte Parte, Opcao Opcao)> Escolher(CatalogoDoModelo catalogo, IReadOnlyCollection<Guid> ids, List<ErroCampo> erros)
    {
        var partes = catalogo.Partes.ToDictionary(p => p.Id);
        var opcoes = catalogo.Opcoes.Where(o => o.Ativo && partes.ContainsKey(o.ParteId)).ToDictionary(o => o.Id);
        if (ids.Any(id => !opcoes.ContainsKey(id))) erros.Add(new("opcoes", "Uma das opções escolhidas não está disponível neste modelo."));
        var porParte = ids.Distinct().Where(opcoes.ContainsKey).Select(id => opcoes[id]).ToLookup(o => o.ParteId);

        var escolhas = new List<(Parte, Opcao)>();
        foreach (var parte in catalogo.Partes.OrderBy(p => p.Ordem))
        {
            var pedidas = porParte[parte.Id].ToList();
            var campo = $"opcoes.{parte.Codigo}";
            if (pedidas.Count > 1) { erros.Add(new(campo, "Escolha só uma opção nesta parte.")); continue; }
            var escolhida = pedidas.FirstOrDefault();
            if (parte.Permissao == PermissaoParte.Fixa)
            {
                var padrao = opcoes.Values.FirstOrDefault(o => o.ParteId == parte.Id && o.Padrao);
                if (escolhida is not null && escolhida != padrao) erros.Add(new(campo, $"A parte \"{parte.Nome}\" não pode ser trocada."));
                escolhida = padrao;
            }
            if (escolhida is not null) escolhas.Add((parte, escolhida));
            else if (parte.Obrigatoria && parte.Permissao != PermissaoParte.Livre) erros.Add(new(campo, $"Escolha uma opção em \"{parte.Nome}\"."));
        }
        return escolhas;
    }

    private static CopiaModelo Copiar(CatalogoDoModelo c, CopiaPapel papel)
    {
        var codigos = c.Partes.ToDictionary(p => p.Id, p => p.Codigo);
        var m = c.Modelo;
        return new(m.Nome, m.TipoPeca, m.Encadernacao, m.PrecoBase, m.Medidas(), papel,
            [.. c.Areas.Where(a => codigos.ContainsKey(a.ParteId)).Select(a => new CopiaArea(codigos[a.ParteId], a.Face, a.Tipo, a.XMm, a.YMm, a.LarguraMm, a.AlturaMm,
                a.PosicaoLivre, a.CorLivre, a.QuantidadeMaxima, a.LimiteCaracteres, a.TamanhoMinMm, a.TamanhoMaxMm))]);
    }
}
