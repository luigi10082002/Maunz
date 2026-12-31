namespace Maunz.Api.Modulos.Compras.Entrega;

/// <summary>Lista do que comprar. A previsão (pedidos aguardando sinal) não entra nas quantidades a comprar.</summary>
public sealed record NecessidadesResposta(IReadOnlyList<FornecedorNecessidadeResposta> Fornecedores, IReadOnlyList<NecessidadeResposta> SemFornecedor,
    IReadOnlyList<PrevisaoResposta> Previsao, IReadOnlyList<ItemSemConsumoResposta> ItensSemConsumo);

/// <summary>O que comprar do fornecedor preferido de cada insumo.</summary>
public sealed record FornecedorNecessidadeResposta(Guid FornecedorId, string Nome, int? PrazoEntregaDias, string? CondicaoPagamento,
    IReadOnlyList<NecessidadeResposta> Insumos);

/// <summary>Sem fornecedor preferido não há embalagem: <c>Embalagens</c> vem nulo e <c>QuantidadeComprar</c> é a própria necessidade.</summary>
public sealed record NecessidadeResposta(Guid InsumoId, string Nome, string Unidade, decimal Consumo, decimal Saldo, decimal AReceber, decimal EstoqueMinimo,
    decimal Necessidade, decimal? QuantidadePorEmbalagem, decimal? Embalagens, decimal QuantidadeComprar, IReadOnlyList<PedidoAtendidoResposta> Pedidos);

/// <summary>Quanto do consumo é de cada pedido.</summary>
public sealed record PedidoAtendidoResposta(Guid PedidoId, int Numero, decimal Quantidade);

/// <summary>Consumo dos pedidos aguardando sinal.</summary>
public sealed record PrevisaoResposta(Guid InsumoId, string Nome, string Unidade, decimal Quantidade);

/// <summary>Peça de pedido a produzir que não gravou consumo (modelo sem ficha técnica completa): não entra na conta.</summary>
public sealed record ItemSemConsumoResposta(Guid PedidoId, int Numero, short Sequencia);
