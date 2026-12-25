using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Pedidos.Dominio;

namespace Maunz.Api.Modulos.Pedidos.Entrega;

/// <summary>
/// Rascunho novo. A papelaria informa o cliente e o canal, "balcao" (o padrão) ou "whatsapp"; para o próprio cliente
/// os dois são ignorados (canal "site"). <c>Itens</c>: a montagem pronta, para criar tudo de uma vez.
/// </summary>
public sealed record PedidoEntrada(Guid? ClienteId = null, string? Canal = null, List<ItemEntrada>? Itens = null);

public sealed record PersonalizacaoEntrada(string? QueroAlgoDiferente);

/// <summary>
/// Uma peça pedida. Preço não entra: o que vier a mais no corpo é ignorado (CA84). <c>Id</c> é o do item já gravado:
/// um item que não vale mais no catálogo só continua na lista se vier com o id e sem mudança.
/// </summary>
public sealed record ItemEntrada(Guid? ModeloId, int? Quantidade, List<Guid>? Opcoes, PersonalizacaoEntrada? Personalizacao = null, Guid? Id = null);

/// <summary>A lista inteira de itens do rascunho, com a versão do pedido que a pessoa viu.</summary>
public sealed record ItensEntrada(List<ItemEntrada>? Itens, int? Versao = null);

/// <summary>O que vai em <c>item_versao.personalizacao</c> (Apêndice B usa nomes com sublinhado).</summary>
public sealed record PersonalizacaoGravada(
    [property: JsonPropertyName("versao_formato")] int VersaoFormato,
    [property: JsonPropertyName("quero_algo_diferente"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? QueroAlgoDiferente)
{
    public static string Escrever(PersonalizacaoEntrada? entrada) =>
        JsonSerializer.Serialize(new PersonalizacaoGravada(1, Normalizacao.TextoOuNulo(entrada?.QueroAlgoDiferente)));

    public static PersonalizacaoEntrada Ler(string json) => new(JsonSerializer.Deserialize<PersonalizacaoGravada>(json)?.QueroAlgoDiferente);
}

public sealed record PedidoResumo(Guid Id, int Numero, Guid ClienteId, string Cliente, string Situacao, decimal Total, DateTimeOffset CriadoEm);

public sealed record EscolhaResposta(string ParteCodigo, Guid OpcaoId, string Nome, decimal Acrescimo, bool Fixa);

/// <summary><c>Motivo</c> preenchido: o item não vale mais no catálogo de agora e fica fora do total.</summary>
public sealed record ItemResposta(Guid Id, Guid ModeloId, string Modelo, int Quantidade, decimal PrecoUnitario, IReadOnlyList<EscolhaResposta> Opcoes, PersonalizacaoEntrada Personalizacao,
    string? Motivo, bool ModeloDisponivel)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Sem avaliação (pedido já enviado), vale a cópia gravada.</summary>
    public static ItemResposta De(ItemVersao i, AvaliacaoDoItem? agora) => new(i.Id, i.ModeloId, JsonSerializer.Deserialize<CopiaModelo>(i.ModeloCopia, Json)!.Nome, i.Quantidade,
        agora?.PrecoUnitario ?? i.PrecoUnitario,
        i.Opcoes.OrderBy(o => o.ParteCodigo, StringComparer.Ordinal).Select(o => new EscolhaResposta(o.ParteCodigo, o.OpcaoId, o.NomeOpcao, o.Acrescimo, agora?.Fixas.Contains(o.OpcaoId) ?? false)).ToList(),
        PersonalizacaoGravada.Ler(i.Personalizacao), agora?.Motivo, agora?.ModeloDisponivel ?? true);
}

public sealed record PedidoResposta(Guid Id, int Numero, Guid ClienteId, string Cliente, string Situacao, string Canal, decimal Total, DateTimeOffset CriadoEm, int Versao, IReadOnlyList<ItemResposta> Itens);

/// <summary>O cliente confirma que conferiu, e o total que viu no resumo: se o preço mudou, precisa conferir de novo.</summary>
public sealed record EnvioEntrada(bool? Conferencia, decimal? Total, int? Versao = null);

/// <summary><c>Ajuste</c> em reais (desconto é negativo) entra na versão nova; sem ele, fica o que havia.</summary>
public sealed record DevolucaoEntrada(string? Comentario, int? Versao = null, decimal? Ajuste = null);

/// <summary>Dias corridos de produção, contados do pagamento do sinal.</summary>
public sealed record AceiteEntrada(int? PrazoProducaoDias, int? Versao = null);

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

    private sealed class ItemValidador : AbstractValidator<ItemEntrada>
    {
        public ItemValidador()
        {
            RuleFor(x => x.ModeloId).NotEmpty().WithMessage("Escolha o modelo.");
            RuleFor(x => x.Quantidade).NotNull().WithMessage("Informe a quantidade.").InclusiveBetween(1, 9999).WithMessage("A quantidade vai de 1 a 9999.");
            RuleFor(x => x.Personalizacao!.QueroAlgoDiferente).MaximumLength(1000).WithMessage("O texto passa de 1000 letras.").When(x => x.Personalizacao is not null);
        }
    }
}

/// <summary>O que o cliente quer mudar no pedido fechado.</summary>
public sealed record SolicitacaoEntrada(string? Descricao, int? Versao = null);

/// <summary>
/// <c>Decisao</c> é "aceitar" ou "negar". Negar exige a <c>Resposta</c> (motivo). Ao aceitar uma alteração,
/// <c>NovoTotal</c> ou <c>NovaEntrega</c> fazem a proposta esperar o cliente.
/// </summary>
public sealed record RespostaEntrada(string? Decisao, string? Resposta = null, decimal? NovoTotal = null, DateOnly? NovaEntrega = null, int? Versao = null);

public sealed record ConfirmacaoEntrada(bool? Confirma, int? Versao = null);

/// <summary><c>Direto</c>: decisão da própria papelaria; cancela o pedido fechado sem abrir solicitação.</summary>
public sealed record CancelamentoEntrada(string? Motivo, int? Versao = null, bool Direto = false);

public sealed record ComentarioEntrada(string? Texto);

/// <summary><c>VersaoPedido</c> é a versão para a próxima gravação no pedido.</summary>
public sealed record SolicitacaoResposta(Guid Id, Guid PedidoId, string Tipo, string Situacao, string? Descricao, decimal TotalAtual, decimal? NovoTotal,
    DateOnly? NovaEntrega, string? Resposta, DateTimeOffset CriadoEm, DateTimeOffset? RespondidoEm, int VersaoPedido);

/// <summary><c>Solicitacao</c> preenchida: o pedido já estava fechado e o cancelamento espera a resposta.</summary>
public sealed record CancelamentoResposta(PedidoResposta Pedido, SolicitacaoResposta? Solicitacao);

public sealed record ComentarioResposta(Guid Id, string Autor, string Texto, DateTimeOffset CriadoEm);
