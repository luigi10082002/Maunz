namespace Maunz.Api.Modulos.Compras.Dominio;

/// <summary>Enum <c>tipo_movimento</c>. O banco confere o sinal de cada tipo.</summary>
public enum TipoMovimento { EntradaCompra, SaidaManual, Perda, Sobra, Ajuste, Estorno, SaidaProducao }

/// <summary>Linha do livro de estoque. Só se inclui; a quantidade tem sinal (entrada positiva).</summary>
public sealed class MovimentoEstoque
{
    private MovimentoEstoque() { }

    public MovimentoEstoque(Guid insumoId, TipoMovimento tipo, decimal quantidade, decimal custoUnitario, Guid? compraRecebimentoId, Guid? compraItemId,
        string? observacao, Guid? usuarioId, DateTimeOffset agora)
    {
        InsumoId = insumoId;
        Tipo = tipo;
        Quantidade = quantidade;
        CustoUnitario = custoUnitario;
        CompraRecebimentoId = compraRecebimentoId;
        CompraItemId = compraItemId;
        Observacao = observacao;
        CriadoPor = usuarioId;
        CriadoEm = agora;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid InsumoId { get; private set; }
    public TipoMovimento Tipo { get; private set; }
    public decimal Quantidade { get; private set; }
    public decimal CustoUnitario { get; private set; }
    public Guid? CompraRecebimentoId { get; private set; }
    public Guid? CompraItemId { get; private set; }
    public Guid? EstornaId { get; private set; }
    public Guid? InventarioId { get; private set; }
    public string? ChaveIdempotencia { get; private set; }
    public string? Observacao { get; private set; }
    public Guid? CriadoPor { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
}
