using FluentValidation;
using Maunz.Api.Modulos.Pagar.Dominio;

namespace Maunz.Api.Modulos.Pagar.Entrega;

/// <summary>Corpo do POST e do PATCH. No POST a categoria nasce ativa.</summary>
public sealed record CategoriaDespesaEntrada(string? Nome, bool? Ativo = null);

public sealed record CategoriaDespesaResposta(Guid Id, string Nome, bool Ativo)
{
    public static CategoriaDespesaResposta De(CategoriaDespesa c) => new(c.Id, c.Nome, c.Ativo);
}

public sealed class CategoriaDespesaValidador : AbstractValidator<CategoriaDespesaEntrada>
{
    public CategoriaDespesaValidador()
    {
        RuleFor(x => x.Nome).Must(n => !string.IsNullOrWhiteSpace(n)).WithMessage("Informe o nome.")
            .Must(n => n is null || n.Trim().Length <= 60).WithMessage("Use até 60 caracteres.");
    }
}
