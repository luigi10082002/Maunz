using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>Por onde o pedido entrou (enum <c>canal_pedido</c>).</summary>
public enum CanalPedido { Site, Balcao, Whatsapp }

/// <summary>
/// Pedido do cliente; o conteúdo fica nas versões. A versão vigente só pode ser apontada depois de gravada
/// (a chave estrangeira confere na hora): grave o pedido, depois a versão e então o ponteiro, na mesma transação.
/// </summary>
public sealed class Pedido : RegistroComRastro
{
    public const short PrioridadeMaxima = 9;

    /// <summary>As situações que aparecem na fila de produção; sem o sinal o pedido não entra.</summary>
    public static readonly StatusPedido[] NaFila = [StatusPedido.SinalPago, StatusPedido.EmProducao, StatusPedido.Pronto];

    private Pedido() { }

    public Pedido(Guid clienteId, CanalPedido canal, Guid? usuarioId, DateTimeOffset agora)
    {
        ClienteId = clienteId;
        Canal = canal;
        Criar(usuarioId, agora);
    }

    public int Numero { get; private set; }
    public Guid ClienteId { get; private set; }
    public CanalPedido Canal { get; private set; }
    public Guid? VersaoVigenteId { get; private set; }
    public StatusPedido Status { get; private set; }
    public DateOnly? EntregaPrevista { get; private set; }
    public DateTimeOffset? FechadoEm { get; private set; }
    public DateTimeOffset? EntregueEm { get; private set; }
    public DateTimeOffset? TermosAceitosEm { get; private set; }
    public short? TermosVersao { get; private set; }
    /// <summary>Prioridade manual na fila de produção (RN88): 0 é a normal, quanto maior, antes.</summary>
    public short Prioridade { get; private set; }

    public void Priorizar(short prioridade, Guid? usuarioId, DateTimeOffset agora)
    {
        Prioridade = prioridade;
        Alterar(usuarioId, agora);
    }

    public void Remarcar(DateOnly entrega, Guid? usuarioId, DateTimeOffset agora)
    {
        EntregaPrevista = entrega;
        Alterar(usuarioId, agora);
    }

    public void ApontarVersao(Guid versaoId, DateTimeOffset agora)
    {
        VersaoVigenteId = versaoId;
        Alterar(null, agora);
    }

    /// <summary>Os itens do rascunho mudaram: sobe a versão e a auditoria cita "itens".</summary>
    public void ItensMudaram(DateTimeOffset agora)
    {
        MarcarRelacao("itens");
        Alterar(null, agora);
    }

    /// <summary>Solicitação criada ou respondida: sobe a versão, para quem viu o pedido antes receber 409.</summary>
    public void SolicitacaoMudou(Guid? usuarioId, DateTimeOffset agora) => Alterar(usuarioId, agora);

    /// <summary>Aceite das regras de cancelamento, antes do sinal (RN63).</summary>
    public void AceitarTermos(short versao, Guid? usuarioId, DateTimeOffset agora)
    {
        TermosAceitosEm = agora;
        TermosVersao = versao;
        Alterar(usuarioId, agora);
    }

    /// <summary>
    /// A entrega conta, em dias corridos, do pagamento do sinal (RN48); sem sinal, do aceite.
    /// O módulo 4 usa ao registrar o pagamento, e a mesma data é o vencimento do saldo (RN40).
    /// </summary>
    public static DateOnly EntregaAPartirDe(DateOnly inicio, short prazoProducaoDias) => inicio.AddDays(prazoProducaoDias);

    /// <summary>Sem sinal a pagar, a entrega já conta do dia do aceite; com sinal, fica em aberto até o pagamento.</summary>
    public static DateOnly? EntregaNoAceite(decimal sinal, DateOnly aceite, short prazoProducaoDias) =>
        sinal == 0 ? EntregaAPartirDe(aceite, prazoProducaoDias) : null;
    public void PreverEntrega(DateOnly data) => EntregaPrevista = data;

    /// <summary>Sem o sinal coberto, o prazo não corre (RN71).</summary>
    public void LimparEntrega() => EntregaPrevista = null;

    /// <summary>A linha do histórico da criação (sem situação anterior).</summary>
    public HistoricoStatus HistoricoDaCriacao() => new(Id, null, Status, CriadoPor, null, CriadoEm);

    /// <summary>Muda a situação pela tabela 7.2. Recusada, nada muda e não há linha de histórico (CA83).</summary>
    public (HistoricoStatus? Historico, string? Recusa) MudarSituacao(StatusPedido para, QuemMuda quem, CondicoesDaMudanca condicoes, Guid? usuarioId, DateTimeOffset agora)
    {
        var recusa = Situacoes.Recusa(Status, para, quem, condicoes);
        if (recusa is not null) return (null, recusa);

        var historico = new HistoricoStatus(Id, Status, para, usuarioId, string.IsNullOrWhiteSpace(condicoes.Motivo) ? null : condicoes.Motivo.Trim(), agora);
        if (Status == StatusPedido.Enviado && para == StatusPedido.AguardandoSinal) FechadoEm = agora;
        if (para == StatusPedido.Entregue) EntregueEm = agora;
        Status = para;
        Alterar(usuarioId, agora);
        return (historico, null);
    }
}

/// <summary>Registro de uma mudança de situação. O banco recusa alterar ou apagar.</summary>
public sealed class HistoricoStatus(Guid pedidoId, StatusPedido? de, StatusPedido para, Guid? usuarioId, string? observacao, DateTimeOffset criadoEm)
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid PedidoId { get; private set; } = pedidoId;
    public StatusPedido? De { get; private set; } = de;
    public StatusPedido Para { get; private set; } = para;
    public Guid? UsuarioId { get; private set; } = usuarioId;
    public string? Observacao { get; private set; } = observacao;
    public DateTimeOffset CriadoEm { get; private set; } = criadoEm;
}
