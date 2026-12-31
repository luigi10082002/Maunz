using FluentValidation;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Receber.Entrega;

namespace Maunz.Api.Modulos.Pagar.Entrega;

/// <summary>Um pagamento feito fora do sistema. <c>versao</c> (ou If-Match) é opcional e não entra na comparação da chave.</summary>
public sealed record PagamentoEntrada(decimal? Valor, string? Forma, DateOnly? PagoEm, int? Versao = null);

public sealed record PagamentoResposta(Guid Id, decimal Valor, string Forma, DateOnly PagoEm, DateTimeOffset? EstornadoEm)
{
    public static PagamentoResposta De(Pagamento p) => new(p.Id, p.Valor, FormaPagamentoResposta.Texto(p.Forma), p.PagoEm, p.EstornadoEm);
}

public sealed record PagamentoRegistradoResposta(PagamentoResposta Pagamento, ContaPagarResposta Conta);

public sealed class PagamentoValidador : AbstractValidator<PagamentoEntrada>
{
    public PagamentoValidador()
    {
        RuleFor(x => x.Valor).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Informe o valor.")
            .GreaterThan(0m).WithMessage("O valor tem de ser maior que zero.")
            .PrecisionScale(12, 2, true).WithMessage("Use até duas casas decimais, até 9.999.999.999,99.");
        RuleFor(x => x.Forma).Must(f => RecebimentoValidador.Forma(f) is not null).WithMessage("Informe uma forma de pagamento válida.");
        RuleFor(x => x.PagoEm).NotNull().WithMessage("Informe a data do pagamento.");
    }
}
