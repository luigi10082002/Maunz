using FluentValidation;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Dominio;

namespace Maunz.Api.Modulos.Receber.Entrega;

public sealed record EstornoEntrada(string? Motivo);

/// <summary>Dinheiro que voltou ao cliente fora do sistema. O custo retido só entra na desistência depois da compra.</summary>
public sealed record ValorDevolvidoEntrada(decimal? Valor, string? Forma, DateOnly? DevolvidoEm, string? Causa, decimal? CustoRetido, string? Motivo);

public sealed record DevolucaoResposta(Guid Id, decimal Valor, string Forma, DateOnly DevolvidoEm, string Causa, decimal CustoRetido)
{
    public static DevolucaoResposta De(Devolucao d) =>
        new(d.Id, d.Valor, FormaPagamentoResposta.Texto(d.Forma), d.DevolvidoEm, PedidoRotas.Texto(d.Causa), d.CustoRetido);
}

public sealed record DevolucaoRegistradaResposta(DevolucaoResposta Devolucao, CobrancasDoPedidoResposta Pedido);

public sealed class EstornoValidador : AbstractValidator<EstornoEntrada>
{
    public EstornoValidador() =>
        RuleFor(x => x.Motivo).Cascade(CascadeMode.Stop)
            .Must(m => !string.IsNullOrWhiteSpace(m)).WithMessage("Informe o motivo do estorno.")
            .MaximumLength(PedidoSolicitacaoRotas.MaximoDoTexto).WithMessage($"O texto passa de {PedidoSolicitacaoRotas.MaximoDoTexto} letras.");
}

public sealed class DevolucaoValidador : AbstractValidator<ValorDevolvidoEntrada>
{
    private const decimal Limite = 10_000_000_000m;

    public DevolucaoValidador()
    {
        RuleFor(x => x.Valor).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Informe o valor.")
            .GreaterThan(0m).WithMessage("O valor tem de ser maior que zero.")
            .LessThan(Limite).WithMessage("O valor ficou fora do limite.")
            .Must(v => decimal.Round(v!.Value, 2) == v).WithMessage("O valor vai até os centavos.");
        RuleFor(x => x.CustoRetido).Cascade(CascadeMode.Stop)
            .Must(v => v is null || (v >= 0m && v < Limite)).WithMessage("O custo retido ficou fora do limite.")
            .Must(v => v is null || decimal.Round(v.Value, 2) == v).WithMessage("O custo retido vai até os centavos.");
        RuleFor(x => x.Forma).Must(f => RecebimentoValidador.Forma(f) is not null).WithMessage("Informe uma forma de pagamento válida.");
        RuleFor(x => x.DevolvidoEm).NotNull().WithMessage("Informe a data da devolução.");
        RuleFor(x => x.Causa).Must(c => Causa(c) is not null).WithMessage("Informe uma causa válida.");
        RuleFor(x => x.Motivo).Cascade(CascadeMode.Stop)
            .Must(m => !string.IsNullOrWhiteSpace(m)).WithMessage("Informe o motivo da devolução.")
            .MaximumLength(PedidoSolicitacaoRotas.MaximoDoTexto).WithMessage($"O texto passa de {PedidoSolicitacaoRotas.MaximoDoTexto} letras.");
    }

    public static CausaDevolucao? Causa(string? texto) =>
        Enum.GetValues<CausaDevolucao>().Where(c => PedidoRotas.Texto(c) == texto).Cast<CausaDevolucao?>().FirstOrDefault();
}
