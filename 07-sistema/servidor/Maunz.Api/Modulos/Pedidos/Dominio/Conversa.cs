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

    /// <summary>jsonb: os itens que o cliente montou para a alteração; nulo quando o pedido é só em texto.</summary>
    public string? Itens { get; private set; }

    public void PedirItens(string itens) => Itens = itens;

    /// <summary>Espera o papeleiro ou o cliente (o mesmo filtro do índice único no banco).</summary>
    public bool Aberta => Status is StatusSolicitacao.Pendente or StatusSolicitacao.AguardandoCliente;

    public void Negar(string motivo, Guid? usuarioId, DateTimeOffset agora) => Responder(StatusSolicitacao.Negada, motivo, usuarioId, agora);

    /// <summary>Aceite sem preço nem prazo novos: não precisa do cliente.</summary>
    public void Aceitar(string? resposta, Guid? usuarioId, DateTimeOffset agora) => Responder(StatusSolicitacao.Aceita, resposta, usuarioId, agora);

    /// <summary>Com preço ou prazo novos, a proposta espera o cliente (RN09).</summary>
    public void Propor(Guid versaoPropostaId, DateOnly? novaEntrega, string? resposta, Guid? usuarioId, DateTimeOffset agora)
    {
        VersaoPropostaId = versaoPropostaId;
        NovaEntrega = novaEntrega;
        Responder(StatusSolicitacao.AguardandoCliente, resposta, usuarioId, agora);
    }

    public void Confirmar(bool aceita) => Status = aceita ? StatusSolicitacao.Aceita : StatusSolicitacao.RecusadaCliente;

    public void Retirar() => Status = StatusSolicitacao.Retirada;

    private void Responder(StatusSolicitacao status, string? resposta, Guid? usuarioId, DateTimeOffset agora)
    {
        Status = status;
        Resposta = resposta;
        RespondidoPor = usuarioId;
        RespondidoEm = agora;
    }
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

    public void Enviada(DateTimeOffset agora)
    {
        Tentativas = SomarTentativa();
        EnviadoEm = agora;
        UltimoErro = null;
    }

    /// <summary>Espera crescente: 1, 2, 4, 8... minutos, até 6 horas. Não desiste: o aviso sai quando o e-mail voltar.</summary>
    public void Falhou(string erro, DateTimeOffset agora)
    {
        Tentativas = SomarTentativa();
        UltimoErro = erro.Length > 500 ? erro[..500] : erro;
        ProximaTentativaEm = agora.AddMinutes(Math.Min(360, 1 << Math.Min(Tentativas - 1, 9)));
    }

    private short SomarTentativa() => (short)Math.Min(Tentativas + 1, short.MaxValue);
}

/// <summary>Imagem de referência enviada com a solicitação.</summary>
public sealed class SolicitacaoArquivo(Guid solicitacaoId, Guid arquivoId)
{
    public Guid SolicitacaoId { get; private set; } = solicitacaoId;
    public Guid ArquivoId { get; private set; } = arquivoId;
}
