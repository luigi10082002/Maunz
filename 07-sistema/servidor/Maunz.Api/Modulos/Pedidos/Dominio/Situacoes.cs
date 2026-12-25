namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>Situação do pedido (enum <c>status_pedido</c>).</summary>
public enum StatusPedido { Rascunho, Enviado, AguardandoSinal, SinalPago, EmProducao, Pronto, Entregue, Cancelado }

/// <summary>De que lado vem a mudança. Não é o papel de acesso: o papeleiro também envia pelos clientes do balcão.</summary>
public enum QuemMuda { Cliente, Papeleiro }

/// <summary>O que o chamador apurou antes de pedir a mudança. O que não for informado conta como não atendido.</summary>
public sealed record CondicoesDaMudanca(bool DadosValidos = false, bool ConferenciaConfirmada = false, bool VersaoAceitaEhAMaisRecente = false,
    bool SinalCoberto = false, bool SolicitacaoAberta = false, bool SaldoPago = false, string? Motivo = null);

/// <summary>As mudanças da tabela 7.2 do documento. O que não está aqui é recusado. Funções puras.</summary>
public static class Situacoes
{
    private sealed record Regra(bool Cliente, Func<QuemMuda, CondicoesDaMudanca, string?> Condicao);

    private static readonly Dictionary<(StatusPedido, StatusPedido), Regra> Permitidas = new()
    {
        [(StatusPedido.Rascunho, StatusPedido.Cancelado)] = new(true, (_, c) => ExigirMotivo(c)),
        [(StatusPedido.Rascunho, StatusPedido.Enviado)] = new(true, (_, c) =>
            !c.DadosValidos ? "O pedido tem dados inválidos." : !c.ConferenciaConfirmada ? "Falta confirmar a conferência." : null),
        [(StatusPedido.Enviado, StatusPedido.Rascunho)] = new(false, (_, c) => ExigirMotivo(c, "O comentário é obrigatório para devolver o pedido.")),
        [(StatusPedido.Enviado, StatusPedido.AguardandoSinal)] = new(false, (_, c) =>
            c.VersaoAceitaEhAMaisRecente ? null : "O pedido mudou. Avalie a versão mais recente."),
        [(StatusPedido.Enviado, StatusPedido.Cancelado)] = new(true, (_, c) => ExigirMotivo(c)),
        [(StatusPedido.AguardandoSinal, StatusPedido.SinalPago)] = new(false, (_, c) => c.SinalCoberto ? null : "O sinal ainda não foi pago por inteiro."),
        [(StatusPedido.AguardandoSinal, StatusPedido.Cancelado)] = new(false, (_, c) => ExigirMotivo(c)),
        [(StatusPedido.SinalPago, StatusPedido.AguardandoSinal)] = new(false, (_, c) => c.SinalCoberto ? "O sinal continua coberto." : null),
        [(StatusPedido.SinalPago, StatusPedido.EmProducao)] = new(false, (_, c) =>
            !c.SinalCoberto ? "O sinal ainda não foi pago por inteiro." : c.SolicitacaoAberta ? "Há uma solicitação aberta." : null),
        [(StatusPedido.SinalPago, StatusPedido.Cancelado)] = new(false, (_, c) => ExigirMotivo(c)),
        [(StatusPedido.EmProducao, StatusPedido.Pronto)] = new(false, (_, _) => null),
        [(StatusPedido.Pronto, StatusPedido.Entregue)] = new(false, (_, c) => c.SaldoPago ? null : "Há saldo em aberto."),
    };

    /// <summary>Por que a mudança é recusada; nulo quando pode acontecer.</summary>
    public static string? Recusa(StatusPedido de, StatusPedido para, QuemMuda quem, CondicoesDaMudanca condicoes)
    {
        if (!Permitidas.TryGetValue((de, para), out var regra)) return "Esta mudança de situação não é permitida.";
        if (quem == QuemMuda.Cliente && !regra.Cliente) return "Só a papelaria pode fazer esta mudança.";
        return regra.Condicao(quem, condicoes);
    }

    private static string? ExigirMotivo(CondicoesDaMudanca c, string mensagem = "Informe o motivo.") =>
        string.IsNullOrWhiteSpace(c.Motivo) ? mensagem : null;
}
