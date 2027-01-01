using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;

namespace Maunz.Api.Modulos.Usuarios.Entrega;

/// <summary>Corpo do PATCH: os dados inteiros. Telefone, prazo das fotos e texto dos termos podem ficar vazios; sem o fuso ou o texto dos termos, fica o que havia.</summary>
public sealed record PapelariaEntrada(string? Nome, string? Telefone, decimal? PercentualSinal, int? DiasRetencaoFoto,
    int? AnosRetencaoFinanceiro, int? DiasLembreteSinal, string? TextoConfirmacao, uint? Versao = null, string? Fuso = null,
    string? TextoTermos = null, string? TextoPrivacidade = null)
{
    public PapelariaEntrada Normalizar() => this with
    {
        Nome = Normalizacao.TextoOuNulo(Nome), Telefone = Normalizacao.TextoOuNulo(Telefone), TextoConfirmacao = Normalizacao.TextoOuNulo(TextoConfirmacao),
        Fuso = Normalizacao.TextoOuNulo(Fuso),
        // Vazio apaga o texto; só a quebra de linha diferente não é mudança.
        TextoTermos = TextoTermos?.ReplaceLineEndings("\n").Trim(),
        TextoPrivacidade = TextoPrivacidade?.ReplaceLineEndings("\n").Trim(),
    };
}

public sealed record GuardaDasFotosResposta(short? DiasRetencaoFoto);

public sealed record PrivacidadeResposta(string Texto);

public sealed record PapelariaResposta(string Nome, string? Telefone, decimal PercentualSinal, short? DiasRetencaoFoto,
    short AnosRetencaoFinanceiro, short DiasLembreteSinal, short VersaoTermos, string TextoConfirmacao, string Fuso, uint Versao,
    string TextoTermos, string TextoPrivacidade)
{
    public static PapelariaResposta De(Papelaria p) => new(p.Nome, p.Telefone, p.PercentualSinal, p.DiasRetencaoFoto,
        p.AnosRetencaoFinanceiro, p.DiasLembreteSinal, p.VersaoTermos, p.TextoConfirmacao, p.Fuso, p.Versao, p.TextoTermos, p.TextoPrivacidade);
}

public sealed class PapelariaValidador : AbstractValidator<PapelariaEntrada>
{
    public PapelariaValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(120).WithMessage("O nome passa de 120 letras.");
        RuleFor(x => x.Telefone).MaximumLength(20).WithMessage("O telefone passa de 20 caracteres.");
        RuleFor(x => x.PercentualSinal).NotNull().WithMessage("Informe o percentual do sinal.")
            .InclusiveBetween(0m, 100m).WithMessage("O sinal vai de 0 a 100%.")
            .PrecisionScale(5, 2, true).WithMessage("O sinal aceita até 2 casas decimais.");
        RuleFor(x => x.DiasRetencaoFoto).InclusiveBetween(1, short.MaxValue).WithMessage("O prazo das fotos começa em 1 dia.");
        RuleFor(x => x.AnosRetencaoFinanceiro).NotNull().WithMessage("Informe os anos de guarda.")
            .InclusiveBetween(1, short.MaxValue).WithMessage("A guarda começa em 1 ano.");
        RuleFor(x => x.DiasLembreteSinal).NotNull().WithMessage("Informe os dias do lembrete.")
            .InclusiveBetween(1, short.MaxValue).WithMessage("O lembrete começa em 1 dia.");
        RuleFor(x => x.Fuso).Cascade(CascadeMode.Stop).MaximumLength(60).WithMessage("O fuso passa de 60 caracteres.")
            .Must(f => Papelaria.FusoValido(f!)).WithMessage("Fuso desconhecido. Use um nome como America/Sao_Paulo.")
            .When(x => x.Fuso is not null);
        RuleFor(x => x.TextoConfirmacao).NotEmpty().WithMessage("Informe o texto de confirmação.")
            .MaximumLength(1000).WithMessage("O texto passa de 1000 letras.");
        RuleFor(x => x.TextoTermos).MaximumLength(10_000).WithMessage("As regras passam de 10.000 letras.");
        RuleFor(x => x.TextoPrivacidade).MaximumLength(20_000).WithMessage("A política passa de 20.000 letras.");
    }
}
