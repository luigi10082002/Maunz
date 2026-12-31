namespace Maunz.Api.Modulos.Compras.Dominio;

/// <summary>Enum <c>tipo_movimento</c>. O banco confere o sinal de cada tipo.</summary>
public enum TipoMovimento { EntradaCompra, SaidaManual, Perda, Sobra, Ajuste, Estorno, SaidaProducao }

/// <summary>Linha do livro de estoque. Só se inclui; a quantidade tem sinal (entrada positiva).</summary>
public sealed class MovimentoEstoque
{
    private MovimentoEstoque() { }

    public MovimentoEstoque(Guid insumoId, TipoMovimento tipo, decimal quantidade, decimal custoUnitario, Guid? compraRecebimentoId, Guid? compraItemId,
        string? observacao, Guid? usuarioId, DateTimeOffset agora)
    {
        InsumoId = insumoId;
        Tipo = tipo;
        Quantidade = quantidade;
        CustoUnitario = custoUnitario;
        CompraRecebimentoId = compraRecebimentoId;
        CompraItemId = compraItemId;
        Observacao = observacao;
        CriadoPor = usuarioId;
        CriadoEm = agora;
    }

    /// <summary>Saída, perda ou sobra lançada à mão; a quantidade vem sem sinal.</summary>
    public static MovimentoEstoque Manual(Guid insumoId, TipoMovimento tipo, decimal quantidade, decimal custoUnitario, string? observacao,
        string chave, Guid? usuarioId, DateTimeOffset agora) =>
        new(insumoId, tipo, ComSinal(tipo, quantidade), custoUnitario, null, null, observacao, usuarioId, agora) { ChaveIdempotencia = chave };

    /// <summary>A diferença de uma contagem: o contado menos o saldo do sistema, com sinal.</summary>
    public static MovimentoEstoque Ajuste(Guid insumoId, decimal diferenca, decimal custoUnitario, Guid inventarioId, string motivo,
        Guid? usuarioId, DateTimeOffset agora) =>
        new(insumoId, TipoMovimento.Ajuste, diferenca, custoUnitario, null, null, motivo, usuarioId, agora) { InventarioId = inventarioId };

    /// <summary>O que um item gastou ao entrar em produção; a quantidade vem sem sinal.</summary>
    public static MovimentoEstoque BaixaDeProducao(Guid itemId, Guid insumoId, decimal quantidade, decimal custoUnitario,
        Guid? usuarioId, DateTimeOffset agora) =>
        new(insumoId, TipoMovimento.SaidaProducao, -quantidade, custoUnitario, null, null, null, usuarioId, agora) { ItemId = itemId };

    public static decimal ComSinal(TipoMovimento tipo, decimal quantidade) =>
        tipo is TipoMovimento.SaidaManual or TipoMovimento.Perda ? -quantidade : quantidade;

    /// <summary>A entrada de compra se corrige na compra, a baixa com perda ou sobra (RN87), e um estorno com outro lançamento.</summary>
    public bool Estornavel => Tipo is TipoMovimento.SaidaManual or TipoMovimento.Perda or TipoMovimento.Sobra or TipoMovimento.Ajuste;

    /// <summary>O movimento de sinal oposto que desfaz este, pelo mesmo custo.</summary>
    public MovimentoEstoque Estornar(string motivo, Guid? usuarioId, DateTimeOffset agora) =>
        new(InsumoId, TipoMovimento.Estorno, -Quantidade, CustoUnitario, null, null, motivo, usuarioId, agora) { EstornaId = Id };

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid InsumoId { get; private set; }
    public TipoMovimento Tipo { get; private set; }
    public decimal Quantidade { get; private set; }
    public decimal CustoUnitario { get; private set; }
    public Guid? CompraRecebimentoId { get; private set; }
    public Guid? CompraItemId { get; private set; }
    public Guid? EstornaId { get; private set; }
    public Guid? InventarioId { get; private set; }
    /// <summary>O item produzido; só a baixa de produção tem.</summary>
    public Guid? ItemId { get; private set; }
    public string? ChaveIdempotencia { get; private set; }
    public string? Observacao { get; private set; }
    public Guid? CriadoPor { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
}
