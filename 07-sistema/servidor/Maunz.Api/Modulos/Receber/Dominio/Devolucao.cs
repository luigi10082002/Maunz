namespace Maunz.Api.Modulos.Receber.Dominio;

/// <summary>Enum <c>causa_devolucao</c>.</summary>
public enum CausaDevolucao { DesistenciaAntesCompra, DesistenciaDepoisCompra, Excedente }

/// <summary>Valor devolvido ao cliente, por cancelamento ou excedente. Só inclusão.</summary>
public sealed class Devolucao
{
    private Devolucao() { }

    public Devolucao(Guid pedidoId, decimal valor, FormaRecebimento forma, DateOnly devolvidoEm, CausaDevolucao causa, decimal custoRetido,
        string motivo, string chaveIdempotencia, Guid? usuarioId, DateTimeOffset agora)
    {
        PedidoId = pedidoId;
        Valor = valor;
        Forma = forma;
        DevolvidoEm = devolvidoEm;
        Causa = causa;
        CustoRetido = custoRetido;
        Motivo = motivo;
        ChaveIdempotencia = chaveIdempotencia;
        CriadoPor = usuarioId;
        CriadoEm = agora;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid PedidoId { get; private set; }
    public decimal Valor { get; private set; }
    public FormaRecebimento Forma { get; private set; }
    public DateOnly DevolvidoEm { get; private set; }
    public CausaDevolucao Causa { get; private set; }
    public decimal CustoRetido { get; private set; }
    public string Motivo { get; private set; } = "";
    public string ChaveIdempotencia { get; private set; } = "";
    public DateTimeOffset CriadoEm { get; private set; }
    public Guid? CriadoPor { get; private set; }
}
