using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>Corpo do POST e do PATCH. A espessura é a de uma folha, em milímetros. <c>Versao</c> só vale no PATCH.</summary>
public sealed record PapelEntrada(string? Nome, int? Gramatura, decimal? EspessuraFolhaMm, uint? Versao = null)
{
    public PapelEntrada Normalizar() => this with { Nome = Normalizacao.TextoOuNulo(Nome) };
}

public sealed record PapelResposta(Guid Id, string Nome, short Gramatura, decimal EspessuraFolhaMm, uint Versao)
{
    public static PapelResposta De(Papel p) => new(p.Id, p.Nome, p.Gramatura, p.EspessuraFolhaMm, p.Versao);
}

public sealed class PapelValidador : AbstractValidator<PapelEntrada>
{
    public PapelValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(80);
        RuleFor(x => x.Gramatura).NotNull().WithMessage("Informe a gramatura.")
            .InclusiveBetween(1, short.MaxValue).WithMessage($"A gramatura vai de 1 a {short.MaxValue} gramas.");
        RuleFor(x => x.EspessuraFolhaMm).NotNull().WithMessage("Informe a espessura da folha.")
            .GreaterThan(0m).WithMessage("A espessura da folha precisa ser maior que zero.")
            .PrecisionScale(5, 3, false).WithMessage("A espessura aceita até 2 dígitos inteiros e 3 casas decimais.");
    }
}
