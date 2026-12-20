using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>Corpo do POST e do PATCH (o PATCH troca todos os campos e exige a <c>versao</c> atual).</summary>
public sealed record ClienteEntrada(string? Nome, string? Email, string? Telefone, string? Cpf, string? Observacao, int? Versao = null)
{
    /// <summary>Vazio vira nulo e o CPF perde a pontuação; roda antes da validação.</summary>
    public ClienteEntrada Normalizar() => this with
    {
        Nome = Normalizacao.TextoOuNulo(Nome),
        Email = Normalizacao.TextoOuNulo(Email),
        Telefone = Normalizacao.TextoOuNulo(Telefone),
        Cpf = Normalizacao.SomenteDigitos(Cpf),
        Observacao = Normalizacao.TextoOuNulo(Observacao),
    };
}

public sealed record ClienteResposta(Guid Id, string Nome, string? Email, string? Telefone, string? Cpf, string? Observacao, int Versao, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm)
{
    public static ClienteResposta De(Cliente c) => new(c.Id, c.Nome, c.Email, c.Telefone, c.Cpf, c.Observacao, c.Versao, c.CriadoEm, c.AtualizadoEm);
}

/// <summary>Regras do cliente. Valida a entrada já normalizada.</summary>
public sealed class ClienteValidador : AbstractValidator<ClienteEntrada>
{
    public ClienteValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(120);
        RuleFor(x => x.Telefone).MaximumLength(20);
        RuleFor(x => x.Email).MaximumLength(254).EmailAddress().WithMessage("Informe um e-mail válido.");
        RuleFor(x => x.Cpf).Length(11).When(x => x.Cpf is not null).WithMessage("O CPF tem 11 números.");
        RuleFor(x => x.Telefone).NotEmpty().When(x => x.Email is null).WithMessage("Informe o telefone ou o e-mail.");
        RuleFor(x => x.Email).NotEmpty().When(x => x.Telefone is null).WithMessage("Informe o telefone ou o e-mail.");
    }
}
