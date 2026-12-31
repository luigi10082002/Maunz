namespace Maunz.Api.Modulos.Estoque.Entrega;

/// <summary>Saldo de um insumo. <c>Baixo</c> é saldo menor que o mínimo (RN84); o excluído nunca é baixo.</summary>
public sealed record SaldoResposta(Guid InsumoId, string Nome, string Unidade, decimal Saldo, decimal EstoqueMinimo, bool Baixo, bool Excluido);

/// <summary>Uma linha do extrato; a quantidade tem sinal.</summary>
public sealed record MovimentoResposta(Guid Id, string Tipo, decimal Quantidade, decimal CustoUnitario, string? Observacao, DateTimeOffset CriadoEm,
    string? CriadoPor, Guid? CompraId, int? CompraNumero, Guid? EstornaId, Guid? InventarioId);
