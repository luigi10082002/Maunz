namespace Maunz.Api.Modulos.Estoque.Dominio;

/// <summary>Uma contagem física do estoque; as diferenças viram movimentos de ajuste.</summary>
public sealed class Inventario
{
    private Inventario() { }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public DateTimeOffset ContadoEm { get; private set; }
    public string? Observacao { get; private set; }
    public Guid? CriadoPor { get; private set; }
    public string Chave { get; private set; } = "";
}

/// <summary>O contado de um insumo, ao lado do saldo que o sistema tinha.</summary>
public sealed class InventarioItem
{
    private InventarioItem() { }

    public Guid InventarioId { get; private set; }
    public Guid InsumoId { get; private set; }
    public decimal SaldoSistema { get; private set; }
    public decimal Contado { get; private set; }
}
