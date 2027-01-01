using System.Text.Json;
using FluentValidation;
using Maunz.Api.Modulos.Receber.Dominio;

namespace Maunz.Api.Modulos.Receber.Entrega;

/// <summary>Corpo do PATCH: liga ou desliga a forma e troca o máximo de parcelas, com a versão atual.</summary>
public sealed record FormaPagamentoEntrada(bool? Ativo, int? MaximoParcelas, uint? Versao = null);

/// <summary>O que o cliente vê de uma forma de pagamento.</summary>
public sealed record FormaAceitaResposta(string Nome, short MaximoParcelas);

public sealed record FormaPagamentoResposta(string Forma, string Nome, bool Ativo, short MaximoParcelas, uint Versao)
{
    public static FormaPagamentoResposta De(FormaPagamento f) => new(Texto(f.Forma), f.Nome, f.Ativo, f.MaximoParcelas, f.Versao);

    /// <summary>O mesmo texto do enum no banco ("cartao_credito").</summary>
    public static string Texto(FormaRecebimento forma) => JsonNamingPolicy.SnakeCaseLower.ConvertName(forma.ToString());
}

public sealed class FormaPagamentoValidador : AbstractValidator<FormaPagamentoEntrada>
{
    public FormaPagamentoValidador()
    {
        RuleFor(x => x.Ativo).NotNull().WithMessage("Informe se a forma está ativa.");
        RuleFor(x => x.MaximoParcelas).NotNull().WithMessage("Informe o máximo de parcelas.")
            .InclusiveBetween(1, FormaPagamento.MaximoDeParcelas).WithMessage("As parcelas vão de 1 a 24.");
    }
}
