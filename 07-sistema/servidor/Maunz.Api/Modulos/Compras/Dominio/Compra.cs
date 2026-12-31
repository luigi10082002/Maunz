using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Compras.Dominio;

/// <summary>Enum <c>status_compra</c>.</summary>
public enum StatusCompra { Rascunho, Enviada, RecebidaParcial, Recebida, Cancelada }

/// <summary>Pedido ao fornecedor. Nasce em rascunho; o número é dado pelo banco.</summary>
public sealed class Compra : RegistroComRastro
{
    private Compra() { }

    public Compra(Guid fornecedorId, DateOnly? previsao, string? observacao, Guid? usuarioId, DateTimeOffset agora)
    {
        FornecedorId = fornecedorId;
        Previsao = previsao;
        Observacao = observacao;
        Criar(usuarioId, agora);
    }

    public int Numero { get; private set; }
    public Guid FornecedorId { get; private set; }
    public StatusCompra Status { get; private set; } = StatusCompra.Rascunho;
    public DateOnly? Previsao { get; private set; }
    public string? Observacao { get; private set; }
    public DateTimeOffset? EnviadaEm { get; private set; }
}
