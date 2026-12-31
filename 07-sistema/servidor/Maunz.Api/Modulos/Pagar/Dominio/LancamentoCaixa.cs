namespace Maunz.Api.Modulos.Pagar.Dominio;

/// <summary>Entrada (positivo) ou saída (negativo) avulsa do caixa: saldo inicial, aporte, retirada. Só inclusão.</summary>
public sealed class LancamentoCaixa
{
    private LancamentoCaixa() { }

    public LancamentoCaixa(DateOnly data, decimal valor, string descricao, Guid? categoriaId, Guid? estornaId, string chaveIdempotencia,
        Guid? usuarioId, DateTimeOffset agora)
    {
        Data = data;
        Valor = valor;
        Descricao = descricao;
        CategoriaId = categoriaId;
        EstornaId = estornaId;
        ChaveIdempotencia = chaveIdempotencia;
        CriadoPor = usuarioId;
        CriadoEm = agora;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public DateOnly Data { get; private set; }
    public decimal Valor { get; private set; }
    public string Descricao { get; private set; } = "";
    public Guid? CategoriaId { get; private set; }
    public string ChaveIdempotencia { get; private set; } = "";
    public Guid? EstornaId { get; private set; }
    public DateTimeOffset CriadoEm { get; private set; }
    public Guid? CriadoPor { get; private set; }
}
