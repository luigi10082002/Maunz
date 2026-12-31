using Maunz.Api.Modulos.Receber.Dominio;

namespace Maunz.Api.Modulos.Pagar.Dominio;

/// <summary>Valor pago de uma conta. Não se apaga nem se corrige: engano se estorna (RN91), e o banco só deixa preencher o estorno uma vez.</summary>
public sealed class Pagamento
{
    private Pagamento() { }

    public Pagamento(Guid contaId, decimal valor, FormaRecebimento forma, DateOnly pagoEm, string chaveIdempotencia, Guid? usuarioId, DateTimeOffset agora)
    {
        ContaId = contaId;
        Valor = valor;
        Forma = forma;
        PagoEm = pagoEm;
        ChaveIdempotencia = chaveIdempotencia;
        CriadoPor = usuarioId;
        CriadoEm = agora;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid ContaId { get; private set; }
    public decimal Valor { get; private set; }
    public FormaRecebimento Forma { get; private set; }
    public DateOnly PagoEm { get; private set; }
    public string ChaveIdempotencia { get; private set; } = "";
    public Guid? EstornadoPor { get; private set; }
    public DateTimeOffset? EstornadoEm { get; private set; }
    public string? MotivoEstorno { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public Guid? CriadoPor { get; private set; }

    public void Estornar(string motivo, Guid? usuarioId, DateTimeOffset agora)
    {
        MotivoEstorno = motivo;
        EstornadoPor = usuarioId;
        EstornadoEm = agora;
    }
}
