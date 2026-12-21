using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>
/// Uma linha da ficha. Origem "base" vale em toda peça e não leva opção; "opcao" só quando o cliente escolhe a opção.
/// O consumo é fixo (<c>Quantidade</c>) ou por fórmula (<c>Formula</c>), nunca os dois.
/// </summary>
public sealed record FichaItemEntrada(Guid? InsumoId, string? Origem, Guid? OpcaoId, decimal? Quantidade, string? Formula);

/// <summary>Corpo do POST: uma ficha nova e completa. Não há edição; mudar é enviar outra.</summary>
public sealed record FichaEntrada(string? Observacao, List<FichaItemEntrada>? Itens)
{
    public FichaEntrada Normalizar() => this with
    {
        Observacao = Normalizacao.TextoOuNulo(Observacao),
        Itens = Itens?.Select(i => i is null ? i! : i with { Origem = Normalizacao.TextoOuNulo(i.Origem), Formula = Normalizacao.TextoOuNulo(i.Formula) }).ToList(),
    };
}

public sealed record FichaItemResposta(Guid Id, Guid InsumoId, string InsumoNome, string Origem, Guid? OpcaoId, string Tipo, decimal? Quantidade, string? Formula);

public sealed record FichaResposta(Guid Id, Guid ModeloId, int Numero, bool Vigente, string? Observacao, IReadOnlyList<FichaItemResposta> Itens, int Versao, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm)
{
    public static FichaResposta De(FichaTecnica f, IReadOnlyList<FichaItemResposta> itens) =>
        new(f.Id, f.ModeloId, f.Numero, f.Vigente, f.Observacao, itens, f.Versao, f.CriadoEm, f.AtualizadoEm);
}

/// <summary>Regras da ficha que não dependem do banco. Insumo e opção existentes são conferidos na rota.</summary>
public sealed class FichaValidador : AbstractValidator<FichaEntrada>
{
    public FichaValidador()
    {
        RuleFor(x => x.Observacao).MaximumLength(500);
        RuleFor(x => x.Itens).NotEmpty().WithMessage("Informe ao menos um item.");
        RuleFor(x => x.Itens!).Must(l => l.All(i => i is not null)).WithMessage("Há um item vazio na lista.").When(x => x.Itens is { Count: > 0 });
        When(x => x.Itens is { Count: > 0 } && x.Itens.All(i => i is not null), () =>
        {
            RuleFor(x => x.Itens!).Must(l => l.GroupBy(i => (i.InsumoId, i.OpcaoId)).All(g => g.Count() == 1 || g.Key.InsumoId is null))
                .WithMessage("A mesma combinação de insumo e opção aparece mais de uma vez.");
            RuleForEach(x => x.Itens).ChildRules(i =>
            {
                i.RuleFor(v => v.InsumoId).NotNull().WithMessage("Informe o insumo.");
                i.RuleFor(v => v.Origem).Must(o => Estrutura.LerEnum<OrigemConsumo>(o) is not null).WithMessage("Use base ou opcao.");
                i.RuleFor(v => v.OpcaoId).Null().WithMessage("A origem base não leva opção.")
                    .When(v => Estrutura.LerEnum<OrigemConsumo>(v.Origem) == OrigemConsumo.Base);
                i.RuleFor(v => v.OpcaoId).NotNull().WithMessage("Informe a opção da origem opcao.")
                    .When(v => Estrutura.LerEnum<OrigemConsumo>(v.Origem) == OrigemConsumo.Opcao);
                i.RuleFor(v => v.Quantidade).Null().WithMessage("Informe a quantidade ou a fórmula, não as duas.").When(v => v.Formula is not null);
                i.RuleFor(v => v.Quantidade).NotNull().WithMessage("Informe a quantidade ou a fórmula.").When(v => v.Formula is null);
                i.RuleFor(v => v.Quantidade).GreaterThan(0m).WithMessage("A quantidade deve ser maior que zero.")
                    .PrecisionScale(12, 3, false).WithMessage("A quantidade aceita até 9 dígitos e 3 casas decimais.");
                i.RuleFor(v => v.Formula).Must(f => Formulas.Registro.ContainsKey(f!)).WithMessage($"Fórmula desconhecida. Use: {Formulas.Lista}.").When(v => v.Formula is not null);
            });
        });
    }
}
