namespace Maunz.Api.Modulos.Producao.Entrega;

/// <summary>Um pedido na fila. <c>Atrasado</c> é a entrega prevista antes de hoje, no dia da papelaria.</summary>
public sealed record PedidoNaFilaResposta(Guid Id, int Numero, Guid ClienteId, string Cliente, string Situacao, int Prioridade,
    DateOnly? EntregaPrevista, bool Atrasado, int Versao);

/// <summary>Prioridade de 0 (normal) a 9; quanto maior, antes na fila.</summary>
public sealed record PrioridadeEntrada(int? Prioridade, int? Versao = null);

/// <summary>A nova data da entrega, combinada pelo papeleiro.</summary>
public sealed record EntregaPrevistaEntrada(DateOnly? Data, int? Versao = null);
