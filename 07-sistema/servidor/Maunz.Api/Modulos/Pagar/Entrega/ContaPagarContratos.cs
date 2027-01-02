using System.ComponentModel;
using FluentValidation;
using Maunz.Api.Modulos.Pagar.Dominio;

namespace Maunz.Api.Modulos.Pagar.Entrega;

/// <summary>Corpo do POST (com <c>parcelas</c>) e do PATCH (com <c>versao</c>).</summary>
public sealed record ContaPagarEntrada(Guid? CategoriaId, string? Descricao, decimal? Valor, DateOnly? Vencimento,
    Guid? FornecedorId = null, int? Parcelas = null, int? Versao = null);

public sealed record ContaPagarCancelamentoEntrada(int? Versao = null);

public sealed record ContaPagarResposta(Guid Id, Guid? FornecedorId, string? Fornecedor, Guid? CompraId, Guid CategoriaId, string Categoria,
    string Descricao, short Parcela, short TotalParcelas, decimal Valor, decimal Pago, DateOnly Vencimento,
    [property: Description("aberta, parcial, paga ou cancelada")] string Situacao,
    [property: Description("Aberta ou parcial com vencimento antes de hoje, no fuso da papelaria.")] bool Vencida,
    DateTimeOffset? CanceladaEm, int Versao, IReadOnlyList<PagamentoResposta> Pagamentos);

public sealed class ContaPagarValidador : AbstractValidator<ContaPagarEntrada>
{
    public ContaPagarValidador()
    {
        RuleFor(x => x.CategoriaId).NotNull().WithMessage("Informe a categoria.");
        RuleFor(x => x.Descricao).Must(d => !string.IsNullOrWhiteSpace(d)).WithMessage("Informe a descrição.")
            .Must(d => d is null || d.Trim().Length <= 200).WithMessage("Use até 200 caracteres.");
        RuleFor(x => x.Valor).NotNull().WithMessage("Informe o valor.")
            .GreaterThan(0).WithMessage("O valor deve ser maior que zero.")
            .PrecisionScale(12, 2, true).WithMessage("Use até duas casas decimais, até 9.999.999.999,99.");
        RuleFor(x => x.Vencimento).NotNull().WithMessage("Informe o vencimento.")
            .InclusiveBetween(new DateOnly(2000, 1, 1), new DateOnly(2100, 12, 31)).WithMessage("Vencimento fora do limite.");
        RuleFor(x => x.Parcelas).InclusiveBetween(1, ContaPagar.MaximoDeParcelas).WithMessage("As parcelas vão de 1 a 48.");
    }
}
