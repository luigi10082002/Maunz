using FluentValidation;
using Maunz.Api.Modulos.Pagar.Dominio;

namespace Maunz.Api.Modulos.Pagar.Entrega;

/// <summary>
/// Lançamento avulso: positivo entra, negativo sai. Com <c>estornaId</c>, desfaz um lançamento errado: vão só o id e a
/// descrição (o motivo), porque data e valor saem do original.
/// </summary>
public sealed record LancamentoCaixaEntrada(DateOnly? Data = null, decimal? Valor = null, string? Descricao = null, Guid? CategoriaId = null,
    Guid? EstornaId = null);

public sealed record LancamentoCaixaResposta(Guid Id, DateOnly Data, decimal Valor, string Descricao, Guid? CategoriaId, Guid? EstornaId)
{
    public static LancamentoCaixaResposta De(LancamentoCaixa l) => new(l.Id, l.Data, l.Valor, l.Descricao, l.CategoriaId, l.EstornaId);
}

/// <summary>Um movimento do período. <c>origem</c>: recebimento, devolucao, pagamento ou lancamento; <c>valor</c> negativo é saída.</summary>
public sealed record MovimentoCaixaResposta(DateOnly Data, string Origem, Guid Id, decimal Valor, string Descricao, string? Forma);

/// <summary><c>saldoFinal</c> = saldo anterior + entradas − saídas + lançamentos avulsos.</summary>
public sealed record CaixaResposta(DateOnly De, DateOnly Ate, decimal SaldoAnterior, decimal Entradas, decimal Saidas, decimal Avulsos,
    decimal SaldoFinal, IReadOnlyList<MovimentoCaixaResposta> Linhas);

/// <summary>O que está em aberto e vence no dia, e o saldo esperado ao fim dele.</summary>
public sealed record DiaDoFluxoResposta(DateOnly Data, decimal AReceber, decimal APagar, decimal Saldo);

/// <summary>
/// <c>saldoAtual</c> é o realizado até hoje. Vencidos em aberto contam hoje; cobranças sem vencimento ficam à parte, em
/// <c>semVencimento</c>, fora dos saldos.
/// </summary>
public sealed record FluxoDeCaixaResposta(DateOnly Hoje, DateOnly Ate, decimal SaldoAtual, decimal SemVencimento, decimal SaldoFinal,
    IReadOnlyList<DiaDoFluxoResposta> Dias);

public sealed class LancamentoCaixaValidador : AbstractValidator<LancamentoCaixaEntrada>
{
    public LancamentoCaixaValidador()
    {
        RuleFor(x => x.Descricao).Cascade(CascadeMode.Stop)
            .Must(d => !string.IsNullOrWhiteSpace(d)).WithMessage("Informe a descrição.")
            .MaximumLength(200).WithMessage("A descrição passa de 200 letras.");
        When(x => x.EstornaId is null, () =>
        {
            RuleFor(x => x.Data).NotNull().WithMessage("Informe a data.");
            RuleFor(x => x.Valor).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Informe o valor.")
                .NotEqual(0m).WithMessage("O valor não pode ser zero.")
                .PrecisionScale(12, 2, true).WithMessage("Use até duas casas decimais, até 9.999.999.999,99.");
        }).Otherwise(() =>
        {
            RuleFor(x => x.Data).Null().WithMessage("O estorno usa a data do lançamento estornado.");
            RuleFor(x => x.Valor).Null().WithMessage("O estorno usa o valor do lançamento estornado.");
            RuleFor(x => x.CategoriaId).Null().WithMessage("O estorno usa a categoria do lançamento estornado.");
        });
    }
}
