using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>Corpo do POST e do PATCH. A unidade vai em texto (un, m, g, kg, folha) para um valor errado virar 422 no campo, e não 400.</summary>
public sealed record InsumoEntrada(string? Nome, string? Unidade, decimal? CustoUnitario, decimal? EstoqueMinimo, int? Versao = null)
{
    public InsumoEntrada Normalizar() => this with { Nome = Normalizacao.TextoOuNulo(Nome), Unidade = Normalizacao.TextoOuNulo(Unidade) };

    /// <summary>A unidade já validada; maiúsculas e minúsculas valem igual.</summary>
    public UnidadeMedida LerUnidadeValida() => Insumos.LerUnidade(Unidade)!.Value;
}

/// <summary>Um fornecedor na lista de um insumo; <c>Preferido</c> marca o principal.</summary>
public sealed record InsumoFornecedorEntrada(Guid? FornecedorId, string? CodigoFornecedor, decimal? UltimoCusto, bool Preferido, decimal? QuantidadePorEmbalagem = null);

/// <summary>Corpo do PUT: a lista inteira que passa a valer e a versão do insumo que a pessoa viu (ou If-Match).</summary>
public sealed record InsumoFornecedoresEntrada(List<InsumoFornecedorEntrada>? Fornecedores, int? Versao = null)
{
    public InsumoFornecedoresEntrada Normalizar() => this with
    {
        Fornecedores = Fornecedores?.Select(f => f is null ? f! : f with { CodigoFornecedor = Normalizacao.TextoOuNulo(f.CodigoFornecedor) }).ToList(),
    };
}

public sealed record InsumoFornecedorResposta(Guid FornecedorId, string Nome, string? CodigoFornecedor, decimal? UltimoCusto, bool Preferido, decimal QuantidadePorEmbalagem);

public sealed record InsumoResposta(Guid Id, string Nome, string Unidade, decimal CustoUnitario, decimal EstoqueMinimo, IReadOnlyList<InsumoFornecedorResposta> Fornecedores, int Versao, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm)
{
    public static InsumoResposta De(Insumo i, IReadOnlyList<InsumoFornecedorResposta> fornecedores) =>
        new(i.Id, i.Nome, Insumos.TextoDaUnidade(i.Unidade), i.CustoUnitario, i.EstoqueMinimo, fornecedores, i.Versao, i.CriadoEm, i.AtualizadoEm);
}

public static class Insumos
{
    public static UnidadeMedida? LerUnidade(string? texto) =>
        Enum.GetValues<UnidadeMedida>().Cast<UnidadeMedida?>().FirstOrDefault(u => string.Equals(u.ToString(), texto, StringComparison.OrdinalIgnoreCase));

    public static string TextoDaUnidade(UnidadeMedida unidade) => unidade.ToString().ToLowerInvariant();
}

/// <summary>Regras do insumo. Valida a entrada já normalizada.</summary>
public sealed class InsumoValidador : AbstractValidator<InsumoEntrada>
{
    public InsumoValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(120);
        RuleFor(x => x.Unidade).Must(u => Insumos.LerUnidade(u) is not null).WithMessage("Use uma unidade válida: un, m, g, kg ou folha.");
        RuleFor(x => x.CustoUnitario).GreaterThanOrEqualTo(0m).WithMessage("O custo não pode ser negativo.")
            .PrecisionScale(12, 4, false).WithMessage("O custo aceita até 8 dígitos e 4 casas decimais.");
        RuleFor(x => x.EstoqueMinimo).GreaterThanOrEqualTo(0m).WithMessage("O estoque mínimo não pode ser negativo.")
            .PrecisionScale(12, 3, false).WithMessage("O estoque mínimo aceita até 9 dígitos e 3 casas decimais.");
    }
}

/// <summary>Regras da lista de fornecedores: no máximo um principal e, havendo lista, um deles é o principal.</summary>
public sealed class InsumoFornecedoresValidador : AbstractValidator<InsumoFornecedoresEntrada>
{
    public InsumoFornecedoresValidador()
    {
        RuleFor(x => x.Fornecedores).NotNull().WithMessage("Informe a lista de fornecedores (pode ser vazia).");
        RuleFor(x => x.Fornecedores!).Must(l => l.All(f => f is not null)).WithMessage("Há um item vazio na lista.").When(x => x.Fornecedores is not null);
        When(x => x.Fornecedores is null || x.Fornecedores.All(f => f is not null), () =>
        {
        RuleFor(x => x.Fornecedores!).Must(l => l.Count(f => f.Preferido) <= 1).WithMessage("Só um fornecedor pode ser o principal.")
            .Must(l => l.Count == 0 || l.Any(f => f.Preferido)).WithMessage("Marque um fornecedor como principal.")
            .Must(l => l.Where(f => f.FornecedorId is not null).Select(f => f.FornecedorId).Distinct().Count() == l.Count(f => f.FornecedorId is not null)).WithMessage("O mesmo fornecedor aparece mais de uma vez.")
            .When(x => x.Fornecedores is not null);
        RuleForEach(x => x.Fornecedores).ChildRules(f =>
        {
            f.RuleFor(v => v.FornecedorId).NotNull().WithMessage("Informe o fornecedor.");
            f.RuleFor(v => v.CodigoFornecedor).MaximumLength(40);
            f.RuleFor(v => v.UltimoCusto).GreaterThanOrEqualTo(0m).WithMessage("O custo não pode ser negativo.")
                .PrecisionScale(12, 4, false).WithMessage("O custo aceita até 8 dígitos e 4 casas decimais.");
            f.RuleFor(v => v.QuantidadePorEmbalagem).GreaterThan(0m).WithMessage("A quantidade por embalagem deve ser maior que zero.")
                .PrecisionScale(12, 3, false).WithMessage("A quantidade por embalagem aceita até 9 dígitos e 3 casas decimais.");
        });
        });
    }
}
