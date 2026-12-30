namespace Maunz.Api.Modulos.Receber.Dominio;

/// <summary>Enum <c>forma_recebimento</c>.</summary>
public enum FormaRecebimento { Pix, Dinheiro, CartaoDebito, CartaoCredito, Transferencia, Outra }

/// <summary>Valor recebido fora do sistema (RN12). Não se apaga nem se corrige: engano se estorna, e o banco só deixa preencher o estorno uma vez.</summary>
public sealed class Recebimento
{
    private Recebimento() { }

    public Recebimento(Guid contaId, decimal valor, FormaRecebimento forma, short parcelas, DateOnly recebidoEm, string chaveIdempotencia, Guid? usuarioId, DateTimeOffset agora)
    {
        ContaId = contaId;
        Valor = valor;
        Forma = forma;
        Parcelas = parcelas;
        RecebidoEm = recebidoEm;
        ChaveIdempotencia = chaveIdempotencia;
        CriadoPor = usuarioId;
        CriadoEm = agora;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid ContaId { get; private set; }
    public decimal Valor { get; private set; }
    public FormaRecebimento Forma { get; private set; }
    public short Parcelas { get; private set; }
    public DateOnly RecebidoEm { get; private set; }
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
