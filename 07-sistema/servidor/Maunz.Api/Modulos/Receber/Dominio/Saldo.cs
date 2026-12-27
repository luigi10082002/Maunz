namespace Maunz.Api.Modulos.Receber.Dominio;

/// <summary>
/// A cobertura é do pedido, não da cobrança (RN69): o líquido são os recebimentos sem estorno menos as devoluções,
/// inclusive os de cobranças já canceladas.
/// </summary>
public sealed record Saldo(decimal Total, decimal Sinal, decimal Liquido)
{
    public static Saldo De(decimal total, decimal sinal, IEnumerable<Recebimento> recebimentos, IEnumerable<Devolucao> devolucoes) =>
        new(total, sinal, recebimentos.Where(r => r.EstornadoEm is null).Sum(r => r.Valor) - devolucoes.Sum(d => d.Valor));

    public bool SinalCoberto => Liquido >= Sinal;
    public bool SaldoPago => Liquido >= Total;

    /// <summary>RN15: total vigente − recebimentos + devoluções, sem ficar negativo.</summary>
    public decimal APagar => Math.Max(0m, Total - Liquido);

    /// <summary>O que passou do total e só sai por devolução (RN44).</summary>
    public decimal Excedente => Math.Max(0m, Liquido - Total);
}
