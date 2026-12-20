using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>Corpo do POST e do PATCH (o PATCH troca todos os campos e exige a <c>versao</c> atual). </summary>
public sealed record FornecedorEntrada(string? Nome, string? Contato, string? Telefone, string? Email, string? Observacao, int? PrazoEntregaDias = null, string? CondicaoPagamento = null, int? Versao = null)
{
    /// <summary>Vazio vira nulo; roda antes da validação.</summary>
    public FornecedorEntrada Normalizar() => this with
    {
        Nome = Normalizacao.TextoOuNulo(Nome),
        Contato = Normalizacao.TextoOuNulo(Contato),
        Telefone = Normalizacao.TextoOuNulo(Telefone),
        Email = Normalizacao.TextoOuNulo(Email),
        Observacao = Normalizacao.TextoOuNulo(Observacao),
        CondicaoPagamento = Normalizacao.TextoOuNulo(CondicaoPagamento),
    };
}

public sealed record FornecedorResposta(Guid Id, string Nome, string? Contato, string? Telefone, string? Email, string? Observacao, int? PrazoEntregaDias, string? CondicaoPagamento, int Versao, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm)
{
    public static FornecedorResposta De(Fornecedor f) => new(f.Id, f.Nome, f.Contato, f.Telefone, f.Email, f.Observacao, f.PrazoEntregaDias, f.CondicaoPagamento, f.Versao, f.CriadoEm, f.AtualizadoEm);
}

/// <summary>Regras do fornecedor. Valida a entrada já normalizada.</summary>
public sealed class FornecedorValidador : AbstractValidator<FornecedorEntrada>
{
    public FornecedorValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(120);
        RuleFor(x => x.Contato).MaximumLength(120);
        RuleFor(x => x.Telefone).MaximumLength(20);
        RuleFor(x => x.PrazoEntregaDias).GreaterThanOrEqualTo(0).WithMessage("O prazo não pode ser negativo.");
        RuleFor(x => x.CondicaoPagamento).MaximumLength(120);
        RuleFor(x => x.Email).MaximumLength(254).EmailAddress().WithMessage("Informe um e-mail válido.");
    }
}
