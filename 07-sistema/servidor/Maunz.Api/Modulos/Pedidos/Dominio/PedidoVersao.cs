namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>Retrato do pedido num momento (RN07). O total sai sempre do cálculo do servidor.</summary>
public sealed class PedidoVersao
{
    private PedidoVersao() { }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid PedidoId { get; private set; }
    public short Numero { get; private set; }
    public Guid CriadoPor { get; private set; }
    public decimal Ajuste { get; private set; }
    public decimal Total { get; private set; }
    /// <summary>% do sinal que o cliente viu no envio; o aceite cobra por ele.</summary>
    public decimal? PercentualSinal { get; private set; }
    /// <summary>Dias corridos de produção combinados no aceite; contam do pagamento do sinal (RN48).</summary>
    public short? PrazoProducaoDias { get; private set; }
    public DateTimeOffset? AceitoClienteEm { get; private set; }
    public DateTimeOffset? AceitoPapeleiroEm { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }

    private readonly List<ItemVersao> _itens = [];
    public IReadOnlyList<ItemVersao> Itens => _itens;

    /// <summary>Nulo quando o desconto do ajuste deixaria o total abaixo de zero.</summary>
    public static PedidoVersao? Montar(Guid pedidoId, short numero, Guid criadoPor, decimal ajuste, IReadOnlyList<ItemVersao> itens, DateTimeOffset agora)
    {
        var total = Precos.Total(itens.Select(i => (i.PrecoUnitario, (int)i.Quantidade)), ajuste);
        if (total is null) return null;
        var versao = new PedidoVersao
        {
            PedidoId = pedidoId, Numero = numero, CriadoPor = criadoPor, Ajuste = Precos.Centavos(ajuste), Total = total.Value, CriadoEm = agora,
        };
        versao._itens.AddRange(itens);
        return versao;
    }

    /// <summary>O envio registra o aceite do cliente (RN04) e o % do sinal que ele viu.</summary>
    public void RegistrarAceiteDoCliente(decimal percentualSinal, DateTimeOffset agora)
    {
        PercentualSinal = percentualSinal;
        AceitoClienteEm = agora;
    }

    /// <summary>Fecha o pedido (RN05). Daqui em diante o banco não deixa a versão mudar (RN07).</summary>
    public void AceitarPeloPapeleiro(short prazoProducaoDias, DateTimeOffset agora)
    {
        PrazoProducaoDias = prazoProducaoDias;
        AceitoPapeleiroEm = agora;
    }

    /// <summary>
    /// Troca os itens e refaz o total. Só vale para o rascunho (versão aceita não muda, RN07), e quem confere é o chamador.
    /// Falso, sem mudar nada, quando o ajuste deixaria o total abaixo de zero.
    /// </summary>
    public bool SubstituirItens(IReadOnlyList<ItemVersao> itens)
    {
        var total = Precos.Total(itens.Select(i => (i.PrecoUnitario, (int)i.Quantidade)), Ajuste);
        if (total is null) return false;
        _itens.Clear();
        _itens.AddRange(itens);
        Total = total.Value;
        return true;
    }
}
