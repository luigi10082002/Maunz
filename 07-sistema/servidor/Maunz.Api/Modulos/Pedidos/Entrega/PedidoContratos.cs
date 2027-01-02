using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;

namespace Maunz.Api.Modulos.Pedidos.Entrega;

/// <summary>
/// Rascunho novo. A papelaria informa o cliente e o canal, "balcao" (o padrão) ou "whatsapp"; para o próprio cliente
/// os dois são ignorados (canal "site"). <c>Itens</c>: a montagem pronta, para criar tudo de uma vez.
/// </summary>
public sealed record PedidoEntrada(Guid? ClienteId = null, string? Canal = null, List<ItemEntrada>? Itens = null);

public sealed record PersonalizacaoEntrada(string? QueroAlgoDiferente, FundosEntrada? Fundos = null, List<TextoEntrada>? Itens = null);

/// <summary>
/// Um texto da capa (Apêndice B). <c>Fonte</c> é o id da fonte no cadastro; <c>Caixa</c>, o tamanho medido na tela, antes do giro.
/// Texto vazio é descartado.
/// </summary>
public sealed record TextoEntrada(string? Id = null, string? Tipo = null, string? Face = null, string? Conteudo = null, string? Fonte = null,
    decimal? TamanhoMm = null, CoresEntrada? Cores = null, decimal? Giro = null, PosicaoEntrada? Posicao = null, CaixaEntrada? Caixa = null,
    EstiloEntrada? Estilo = null, string? Alinhar = null, EspacamentoEntrada? Espacamento = null, string? Efeito = null, decimal? Opacidade = null);

public sealed record CoresEntrada(string? Letra = null, string? Fundo = null);

public sealed record PosicaoEntrada(string? Tipo = null, decimal? XMm = null, decimal? YMm = null, int? Coluna = null, int? Linha = null);

public sealed record CaixaEntrada(decimal? LarguraMm = null, decimal? AlturaMm = null);

public sealed record EstiloEntrada(bool Negrito = false, bool Italico = false, bool Sublinhado = false, bool Maiusculas = false);

public sealed record EspacamentoEntrada(decimal? Letras = null, decimal? Linhas = null);

public sealed record FundosEntrada(FundoEntrada? Frente = null, FundoEntrada? Verso = null);

/// <summary>Foto de fundo de uma face. <c>Zoom</c> 1 cobre a face exata; <c>X</c> e <c>Y</c> vão de -1 a 1 (Apêndice B).</summary>
public sealed record FundoEntrada(Guid? ArquivoId, decimal? Zoom = null, decimal? X = null, decimal? Y = null, bool? Cobrir = null);

/// <summary>
/// Uma peça pedida. Preço não entra: o que vier a mais no corpo é ignorado (CA84). <c>Id</c> é o do item já gravado:
/// um item que não vale mais no catálogo só continua na lista se vier com o id e sem mudança.
/// </summary>
public sealed record ItemEntrada(Guid? ModeloId, int? Quantidade, List<Guid>? Opcoes, PersonalizacaoEntrada? Personalizacao = null, Guid? Id = null);

/// <summary>A lista inteira de itens do rascunho, com a versão do pedido que a pessoa viu.</summary>
public sealed record ItensEntrada(List<ItemEntrada>? Itens, int? Versao = null);

/// <summary>Converte a personalização da API para a gravada, e de volta.</summary>
public static class PersonalizacaoDaApi
{
    public static PersonalizacaoGravada Gravada(PersonalizacaoEntrada? entrada)
    {
        var fundos = new FundosGravados(Fundo(entrada?.Fundos?.Frente), Fundo(entrada?.Fundos?.Verso));
        return new(1, Normalizacao.TextoOuNulo(entrada?.QueroAlgoDiferente), fundos == new FundosGravados(null, null) ? null : fundos,
            entrada?.Itens is { Count: > 0 } textos ? textos.Select(Texto).ToList() : null);
    }

    public static string Escrever(PersonalizacaoEntrada? entrada) => Gravada(entrada).Escrever();

    public static PersonalizacaoEntrada Ler(string json)
    {
        var gravada = PersonalizacaoGravada.Ler(json);
        return new(gravada.QueroAlgoDiferente, gravada.Fundos is { } f ? new(Fundo(f.Frente), Fundo(f.Verso)) : null,
            gravada.Itens?.Select(Texto).ToList());
    }

    /// <summary>O que falta vira o padrão do protótipo; o obrigatório fica vazio, para o domínio recusar.</summary>
    private static TextoGravado Texto(TextoEntrada t, int indice) => new(
        t.Id ?? $"texto-{indice + 1}", t.Tipo ?? "texto", t.Face ?? "", t.Conteudo ?? "", t.Fonte ?? "", t.TamanhoMm ?? 0m,
        new(t.Cores?.Letra, t.Cores?.Fundo), t.Giro ?? 0m,
        new(t.Posicao?.Tipo ?? "auto", t.Posicao?.XMm, t.Posicao?.YMm, t.Posicao?.Coluna, t.Posicao?.Linha),
        t.Caixa is { } c ? new(c.LarguraMm ?? 0m, c.AlturaMm ?? 0m) : null,
        new(t.Estilo?.Negrito ?? false, t.Estilo?.Italico ?? false, t.Estilo?.Sublinhado ?? false, t.Estilo?.Maiusculas ?? false),
        t.Alinhar ?? "centro", new(t.Espacamento?.Letras ?? 0m, t.Espacamento?.Linhas ?? 1.2m), t.Efeito ?? "nenhum", t.Opacidade ?? 1m);

    private static TextoEntrada Texto(TextoGravado t) => new(t.Id, t.Tipo, t.Face, t.Conteudo, t.Fonte, t.TamanhoMm,
        new(t.Cores.Letra, t.Cores.Fundo), t.Giro,
        new(t.Posicao.Tipo, t.Posicao.XMm, t.Posicao.YMm, t.Posicao.Coluna, t.Posicao.Linha),
        t.Caixa is { } c ? new(c.LarguraMm, c.AlturaMm) : null,
        new(t.Estilo.Negrito, t.Estilo.Italico, t.Estilo.Sublinhado, t.Estilo.Maiusculas),
        t.Alinhar, new(t.Espacamento.Letras, t.Espacamento.Linhas), t.Efeito, t.Opacidade);

    private static FundoGravado? Fundo(FundoEntrada? f) =>
        f is null ? null : new(f.ArquivoId!.Value, f.Zoom ?? 1m, f.X ?? 0m, f.Y ?? 0m, f.Cobrir ?? true);

    private static FundoEntrada? Fundo(FundoGravado? f) => f is null ? null : new(f.ArquivoId, f.Zoom, f.X, f.Y, f.Cobrir);
}

/// <summary><c>Devolucao</c>: o comentário da papelaria no rascunho devolvido, que não pode mais ser apagado.</summary>
public sealed record PedidoResumo(Guid Id, int Numero, Guid ClienteId, string Cliente, string Situacao, decimal Total, DateTimeOffset CriadoEm,
    string? Devolucao = null);

public sealed record EscolhaResposta(string ParteCodigo, Guid OpcaoId, string Nome, decimal Acrescimo, bool Fixa, JsonElement? Valor);

/// <summary>
/// <c>Motivo</c> preenchido: o item não vale mais no catálogo de agora e fica fora do total.
/// <c>FotosRemovidas</c>: fotos da personalização já apagadas no prazo (RN64); o pedido segue legível sem a imagem.
/// <c>Medidas</c>, <c>EspessuraFolhaMm</c> e o <c>Valor</c> das escolhas: a aparência para a prévia 3D (RN18).
/// </summary>
public sealed record ItemResposta(Guid Id, Guid ModeloId, string Modelo, int Quantidade, decimal PrecoUnitario, IReadOnlyList<EscolhaResposta> Opcoes, PersonalizacaoEntrada Personalizacao,
    string? Motivo, bool ModeloDisponivel, IReadOnlyList<Guid> FotosRemovidas, MedidasModelo Medidas, decimal EspessuraFolhaMm)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Sem avaliação (pedido já enviado), vale a cópia gravada.</summary>
    public static ItemResposta De(ItemVersao i, AvaliacaoDoItem? agora, IReadOnlyCollection<Guid> removidas)
    {
        // O rascunho segue o catálogo até o envio, como o preço; depois vale a cópia gravada.
        var aparencia = agora?.Atual ?? i;
        var copia = JsonSerializer.Deserialize<CopiaModelo>(aparencia.ModeloCopia, Json)!;
        var valores = aparencia.Opcoes.ToDictionary(o => o.OpcaoId, o => o.Valor);
        return new(i.Id, i.ModeloId, JsonSerializer.Deserialize<CopiaModelo>(i.ModeloCopia, Json)!.Nome, i.Quantidade,
            agora?.PrecoUnitario ?? i.PrecoUnitario,
            i.Opcoes.OrderBy(o => o.ParteCodigo, StringComparer.Ordinal).Select(o => new EscolhaResposta(o.ParteCodigo, o.OpcaoId, o.NomeOpcao, o.Acrescimo,
                agora?.Fixas.Contains(o.OpcaoId) ?? false, Aparencia(valores.GetValueOrDefault(o.OpcaoId) ?? o.Valor))).ToList(),
            PersonalizacaoDaApi.Ler(i.Personalizacao), agora?.Motivo, agora?.ModeloDisponivel ?? true,
            PersonalizacaoGravada.Ler(i.Personalizacao).ArquivoIds().Where(removidas.Contains).ToList(),
            copia.Medidas, copia.Papel.EspessuraFolhaMm);
    }

    private static JsonElement? Aparencia(string? valor) => valor is null ? null : JsonSerializer.Deserialize<JsonElement>(valor);
}

/// <summary><c>Alertas</c> só vem na entrada em produção: saldo que ficou negativo e item sem consumo.</summary>
public sealed record PedidoResposta(Guid Id, int Numero, Guid ClienteId, string Cliente, string Situacao, string Canal, decimal Total, DateTimeOffset CriadoEm, int Versao, IReadOnlyList<ItemResposta> Itens,
    IReadOnlyList<string>? Alertas = null, string? Devolucao = null);

/// <summary>O cliente confirma que conferiu, e o total que viu no resumo: se o preço mudou, precisa conferir de novo.</summary>
public sealed record EnvioEntrada(bool? Conferencia, decimal? Total, int? Versao = null);

/// <summary><c>Ajuste</c> em reais (desconto é negativo) entra na versão nova; sem ele, fica o que havia.</summary>
public sealed record DevolucaoEntrada(string? Comentario, int? Versao = null, decimal? Ajuste = null);

/// <summary>Dias corridos de produção, contados do pagamento do sinal.</summary>
public sealed record AceiteEntrada(int? PrazoProducaoDias, int? Versao = null);

/// <summary><c>Situacao</c>: em_producao, pronto ou entregue.</summary>
public sealed record SituacaoEntrada(string? Situacao, int? Versao = null);

public sealed record ResumoResposta(Guid Id, int Numero, string Situacao, IReadOnlyList<ItemResposta> Itens, decimal Ajuste, decimal Total,
    decimal PercentualSinal, decimal Sinal, decimal Saldo, string TextoConfirmacao, int Versao);

public sealed class PedidoValidador : AbstractValidator<PedidoEntrada>
{
    public PedidoValidador()
    {
        RuleFor(x => x.ClienteId).NotEmpty().WithMessage("Escolha o cliente.");
        RuleFor(x => x.Canal).Must(c => c is null or "site" or "balcao" or "whatsapp").WithMessage("O canal é balcão ou WhatsApp.");
    }
}

public sealed class ItensValidador : AbstractValidator<ItensEntrada>
{
    public const int MaximoDeItens = 50;

    public ItensValidador()
    {
        RuleFor(x => x.Itens).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Informe os itens.")
            .Must(i => i!.Count <= MaximoDeItens).WithMessage($"O pedido leva até {MaximoDeItens} itens.");
        RuleForEach(x => x.Itens).Cascade(CascadeMode.Stop).NotNull().WithMessage("Item vazio.").SetValidator(new ItemValidador());
    }

    /// <summary>Teto para o corpo; o limite por face é o da área do modelo.</summary>
    private const int MaximoDeTextos = 100;

    private sealed class ItemValidador : AbstractValidator<ItemEntrada>
    {
        public ItemValidador()
        {
            RuleFor(x => x.ModeloId).NotEmpty().WithMessage("Escolha o modelo.");
            RuleFor(x => x.Quantidade).NotNull().WithMessage("Informe a quantidade.").InclusiveBetween(1, 9999).WithMessage("A quantidade vai de 1 a 9999.");
            RuleFor(x => x.Personalizacao!.QueroAlgoDiferente).MaximumLength(1000).WithMessage("O texto passa de 1000 letras.").When(x => x.Personalizacao is not null);
            RuleFor(x => x.Personalizacao!.Itens!).Must(l => l.Count <= MaximoDeTextos && l.All(t => t is not null)).WithMessage($"Cada item leva até {MaximoDeTextos} textos, sem item vazio na lista.")
                .When(x => x.Personalizacao?.Itens is not null);
            RuleFor(x => x.Personalizacao!.Fundos!.Frente!).SetValidator(new FundoValidador()).When(x => x.Personalizacao?.Fundos?.Frente is not null);
            RuleFor(x => x.Personalizacao!.Fundos!.Verso!).SetValidator(new FundoValidador()).When(x => x.Personalizacao?.Fundos?.Verso is not null);
        }
    }
}

/// <summary>O que o cliente quer mudar no pedido fechado. <c>Arquivos</c>: imagens de referência já enviadas por quem solicita.</summary>
/// <summary><c>Itens</c>: a lista inteira do pedido como o cliente quer que fique, montada no personalizador (como no rascunho).</summary>
public sealed record SolicitacaoEntrada(string? Descricao, int? Versao = null, List<Guid>? Arquivos = null, List<ItemEntrada>? Itens = null);

/// <summary>O jsonb <c>solicitacao.itens</c>.</summary>
public sealed record ItensDaSolicitacao(List<ItemEntrada> Itens, [property: JsonPropertyName("versao_formato")] int VersaoFormato = 1)
{
    public string Escrever() => JsonSerializer.Serialize(this, JsonSerializerOptions.Web);

    public static List<ItemEntrada>? Ler(string? gravado) =>
        gravado is null ? null : JsonSerializer.Deserialize<ItensDaSolicitacao>(gravado, JsonSerializerOptions.Web)!.Itens;
}

/// <summary>
/// <c>Decisao</c> é "aceitar" ou "negar". Negar exige a <c>Resposta</c> (motivo). Ao aceitar uma alteração,
/// <c>NovoTotal</c>, <c>NovaEntrega</c> ou <c>Itens</c> fazem a proposta esperar o cliente. Sem <c>Itens</c>, valem os
/// pedidos na solicitação.
/// </summary>
public sealed record RespostaEntrada(string? Decisao, string? Resposta = null, decimal? NovoTotal = null, DateOnly? NovaEntrega = null, int? Versao = null,
    List<ItemEntrada>? Itens = null);

public sealed record ConfirmacaoEntrada(bool? Confirma, int? Versao = null);

/// <summary><c>Direto</c>: decisão da própria papelaria; cancela o pedido fechado sem abrir solicitação.</summary>
public sealed record CancelamentoEntrada(string? Motivo, int? Versao = null, bool Direto = false);

public sealed record ComentarioEntrada(string? Texto);

/// <summary>
/// <c>VersaoPedido</c> é a versão para a próxima gravação no pedido. <c>AlertaCompra</c>: já houve compra de insumos para o
/// pedido (UC10); só a papelaria recebe, o cliente vê nulo. <c>ItensPropostos</c>: os da proposta que espera o cliente ou, na
/// pendente, os pedidos montados com o catálogo de agora, com o total em <c>NovoTotal</c> (nulos se já não dá para montar).
/// <c>ItensPedidos</c>: só na pendente com itens, como o cliente os mandou.
/// </summary>
public sealed record SolicitacaoResposta(Guid Id, Guid PedidoId, string Tipo, string Situacao, string? Descricao, decimal TotalAtual, decimal? NovoTotal,
    DateOnly? NovaEntrega, string? Resposta, DateTimeOffset CriadoEm, DateTimeOffset? RespondidoEm, int VersaoPedido, IReadOnlyList<Guid> Arquivos,
    bool? AlertaCompra = null, IReadOnlyList<ItemResposta>? ItensPropostos = null,
    IReadOnlyList<ItemEntrada>? ItensPedidos = null);

/// <summary><c>Solicitacao</c> preenchida: o pedido já estava fechado e o cancelamento espera a resposta.</summary>
public sealed record CancelamentoResposta(PedidoResposta Pedido, SolicitacaoResposta? Solicitacao);

public sealed record ComentarioResposta(Guid Id, string Autor, string Texto, DateTimeOffset CriadoEm);

public sealed class FundoValidador : AbstractValidator<FundoEntrada>
{
    public const decimal ZoomMaximo = 10m;

    public FundoValidador()
    {
        RuleFor(x => x.ArquivoId).NotEmpty().WithMessage("Informe a foto.");
        RuleFor(x => x.Zoom).InclusiveBetween(0.1m, ZoomMaximo).WithMessage($"O zoom vai de 0,1 a {ZoomMaximo}.");
        RuleFor(x => x.Zoom).GreaterThanOrEqualTo(1m).WithMessage("Para ocupar a capa toda, o zoom não pode ser menor que 1.").When(x => x.Cobrir ?? true);
        RuleFor(x => x.X).InclusiveBetween(-1m, 1m).WithMessage("A posição vai de -1 a 1.");
        RuleFor(x => x.Y).InclusiveBetween(-1m, 1m).WithMessage("A posição vai de -1 a 1.");
    }
}
