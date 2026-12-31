namespace Maunz.Api.Modulos.Compras.Dominio;

/// <summary>Uma chegada de material, total ou parcial, de uma compra.</summary>
public sealed class CompraRecebimento(Guid compraId, DateOnly recebidoEm, string chaveIdempotencia, Guid? criadoPor, DateTimeOffset criadoEm)
{
    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid CompraId { get; private set; } = compraId;
    public DateOnly RecebidoEm { get; private set; } = recebidoEm;
    public string ChaveIdempotencia { get; private set; } = chaveIdempotencia;
    public Guid? CriadoPor { get; private set; } = criadoPor;
    public DateTimeOffset CriadoEm { get; private set; } = criadoEm;
}
