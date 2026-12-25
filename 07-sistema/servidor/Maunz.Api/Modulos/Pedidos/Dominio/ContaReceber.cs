using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>Enum <c>tipo_cobranca</c>.</summary>
public enum TipoCobranca { Sinal, Saldo }

/// <summary>Cobrança de um pedido, criada no aceite (RN39). O saldo tem vencimento; o sinal, não.</summary>
public sealed class ContaReceber : RegistroComRastro
{
    private ContaReceber() { }

    public ContaReceber(Guid pedidoId, TipoCobranca tipo, decimal valor, DateOnly? vencimento, Guid? usuarioId, DateTimeOffset agora)
    {
        PedidoId = pedidoId;
        Tipo = tipo;
        Valor = valor;
        Vencimento = vencimento;
        Criar(usuarioId, agora);
    }

    public Guid PedidoId { get; private set; }
    public TipoCobranca Tipo { get; private set; }
    public decimal Valor { get; private set; }
    public DateOnly? Vencimento { get; private set; }
    public DateTimeOffset? CanceladaEm { get; private set; }
}
