namespace Maunz.Api.Modulos.Privacidade.Dominio;

/// <summary>Pedido do titular dos dados (UC19): cópia ou exclusão.</summary>
public sealed class PedidoTitular
{
    public const string Copia = "copia", Exclusao = "exclusao";
    public const string Pendente = "pendente", Concluido = "concluido", Recusado = "recusado";

    private PedidoTitular() { }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid ClienteId { get; private set; }
    public string Tipo { get; private set; } = "";
    public string Status { get; private set; } = Pendente;
    public string? Motivo { get; private set; }
    public DateTimeOffset PedidoEm { get; private set; }
    public DateTimeOffset? AtendidoEm { get; private set; }
    public Guid? AtendidoPor { get; private set; }

    /// <summary>A cópia é gerada na hora do download: o pedido já nasce atendido.</summary>
    public static PedidoTitular DeCopia(Guid clienteId, Guid? atendidoPor, DateTimeOffset agora) => new()
    {
        ClienteId = clienteId,
        Tipo = Copia,
        Status = Concluido,
        PedidoEm = agora,
        AtendidoEm = agora,
        AtendidoPor = atendidoPor,
    };

    /// <summary>RN65: a exclusão espera o papeleiro confirmar.</summary>
    public static PedidoTitular DeExclusao(Guid clienteId, DateTimeOffset agora) => new()
    {
        ClienteId = clienteId,
        Tipo = Exclusao,
        PedidoEm = agora,
    };

    public void Recusar(string motivo, Guid? atendidoPor, DateTimeOffset agora)
    {
        Status = Recusado;
        Motivo = motivo;
        AtendidoEm = agora;
        AtendidoPor = atendidoPor;
    }

    public void Concluir(Guid? atendidoPor, DateTimeOffset agora)
    {
        Status = Concluido;
        AtendidoEm = agora;
        AtendidoPor = atendidoPor;
    }
}
