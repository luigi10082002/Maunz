namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>Enum <c>tipo_solicitacao</c>.</summary>
public enum TipoSolicitacao { Alteracao, Cancelamento }

/// <summary>Enum <c>status_solicitacao</c>.</summary>
public enum StatusSolicitacao { Pendente, AguardandoCliente, Aceita, Negada, RecusadaCliente, Retirada }

/// <summary>Pedido de alteração ou cancelamento depois do fechamento. Só uma aberta por pedido (RN10).</summary>
public sealed class Solicitacao(Guid pedidoId, Guid versaoBaseId, TipoSolicitacao tipo, string? descricao, DateTimeOffset criadoEm)
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid PedidoId { get; private set; } = pedidoId;
    public Guid VersaoBaseId { get; private set; } = versaoBaseId;
    public Guid? VersaoPropostaId { get; private set; }
    public TipoSolicitacao Tipo { get; private set; } = tipo;
    public StatusSolicitacao Status { get; private set; }
    public string? Descricao { get; private set; } = descricao;
    public DateOnly? NovaEntrega { get; private set; }
    public string? Resposta { get; private set; }
    public Guid? RespondidoPor { get; private set; }
    public DateTimeOffset? RespondidoEm { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = criadoEm;
}

/// <summary>Conversa sobre o pedido.</summary>
public sealed class Comentario(Guid pedidoId, Guid autorId, string texto, DateTimeOffset criadoEm)
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid PedidoId { get; private set; } = pedidoId;
    public Guid AutorId { get; private set; } = autorId;
    public string Texto { get; private set; } = texto;
    public DateTimeOffset CriadoEm { get; private set; } = criadoEm;
}

/// <summary>Aviso por e-mail na fila (outbox): gravado junto com o dado e enviado depois.</summary>
public sealed class Notificacao(Guid usuarioId, Guid? pedidoId, string tipo, DateTimeOffset criadoEm)
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid UsuarioId { get; private set; } = usuarioId;
    public Guid? PedidoId { get; private set; } = pedidoId;
    public string Tipo { get; private set; } = tipo;
    public short Tentativas { get; private set; }
    public string? UltimoErro { get; private set; }
    public DateTimeOffset ProximaTentativaEm { get; private set; } = criadoEm;
    public DateTimeOffset? EnviadoEm { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; } = criadoEm;
}
