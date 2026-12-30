using FluentValidation;
using Maunz.Api.Modulos.Receber.Dominio;

namespace Maunz.Api.Modulos.Receber.Entrega;

/// <summary>
/// Um pagamento feito fora do sistema. <c>confirmarDiferenca</c> libera o valor diferente do que falta na cobrança;
/// não faz parte do que a chave de idempotência compara.
/// </summary>
public sealed record RecebimentoEntrada(decimal? Valor, string? Forma, int? Parcelas, DateOnly? RecebidoEm, bool ConfirmarDiferenca = false);

public sealed record RecebimentoResposta(Guid Id, decimal Valor, string Forma, short Parcelas, DateOnly RecebidoEm, DateTimeOffset? EstornadoEm)
{
    public static RecebimentoResposta De(Recebimento r) =>
        new(r.Id, r.Valor, FormaPagamentoResposta.Texto(r.Forma), r.Parcelas, r.RecebidoEm, r.EstornadoEm);
}

public sealed record CobrancaResposta(Guid Id, string Tipo, decimal Valor, DateOnly? Vencimento, bool Cancelada,
    IReadOnlyList<RecebimentoResposta> Recebimentos);

/// <summary>A situação do dinheiro de um pedido: a cobertura é do pedido, não de cada cobrança (RN69).</summary>
public sealed record CobrancasDoPedidoResposta(Guid PedidoId, string Situacao, decimal Total, decimal Sinal, decimal Recebido,
    decimal APagar, decimal Excedente, DateOnly? EntregaPrevista, IReadOnlyList<CobrancaResposta> Cobrancas,
    IReadOnlyList<DevolucaoResposta> Devolucoes, decimal? DevolucaoSugerida);

public sealed record RecebimentoRegistradoResposta(RecebimentoResposta Recebimento, CobrancasDoPedidoResposta Pedido);

public sealed class RecebimentoValidador : AbstractValidator<RecebimentoEntrada>
{
    public RecebimentoValidador()
    {
        RuleFor(x => x.Valor).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Informe o valor.")
            .GreaterThan(0m).WithMessage("O valor tem de ser maior que zero.")
            .LessThan(10_000_000_000m).WithMessage("O valor ficou fora do limite.")
            .Must(v => decimal.Round(v!.Value, 2) == v).WithMessage("O valor vai até os centavos.");
        RuleFor(x => x.Forma).Must(f => Forma(f) is not null).WithMessage("Informe uma forma de pagamento válida.");
        RuleFor(x => x.Parcelas).InclusiveBetween(1, FormaPagamento.MaximoDeParcelas).WithMessage("As parcelas vão de 1 a 24.");
        RuleFor(x => x.RecebidoEm).NotNull().WithMessage("Informe a data do recebimento.");
    }

    public static FormaRecebimento? Forma(string? texto) =>
        Enum.GetValues<FormaRecebimento>().Where(f => FormaPagamentoResposta.Texto(f) == texto).Cast<FormaRecebimento?>().FirstOrDefault();
}
