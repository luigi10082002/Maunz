namespace Maunz.Api.Modulos.Estoque.Dominio;

/// <summary>Uma contagem física do estoque; as diferenças viram movimentos de ajuste.</summary>
public sealed class Inventario
{
    private Inventario() { }

    public Inventario(DateTimeOffset contadoEm, string? observacao, string chave, Guid? usuarioId)
    {
        ContadoEm = Instante(contadoEm);
        Observacao = observacao;
        Chave = chave;
        CriadoPor = usuarioId;
    }

    /// <summary>Em UTC e até o microssegundo, como o banco guarda: a repetição compara o mesmo valor.</summary>
    public static DateTimeOffset Instante(DateTimeOffset quando) => new(quando.UtcTicks - quando.UtcTicks % 10, TimeSpan.Zero);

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

    public InventarioItem(Guid inventarioId, Guid insumoId, decimal saldoSistema, decimal contado)
    {
        InventarioId = inventarioId;
        InsumoId = insumoId;
        SaldoSistema = saldoSistema;
        Contado = contado;
    }

    public Guid InventarioId { get; private set; }
    public Guid InsumoId { get; private set; }
    public decimal SaldoSistema { get; private set; }
    public decimal Contado { get; private set; }
}
