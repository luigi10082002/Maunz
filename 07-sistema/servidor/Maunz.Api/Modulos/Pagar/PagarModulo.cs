using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Modulos.Pagar.Entrega;

namespace Maunz.Api.Modulos.Pagar;

public static class PagarModulo
{
    public static IServiceCollection AddPagar(this IServiceCollection servicos) =>
        servicos
            .AddSingleton<IValidator<CategoriaDespesaEntrada>, CategoriaDespesaValidador>()
            .AddSingleton<IRotas, CategoriaDespesaRotas>()
            .AddSingleton<IValidator<ContaPagarEntrada>, ContaPagarValidador>()
            .AddSingleton<IRotas, ContaPagarRotas>()
            .AddSingleton<IValidator<PagamentoEntrada>, PagamentoValidador>()
            .AddSingleton<IRotas, PagamentoRotas>()
            .AddSingleton<IValidator<LancamentoCaixaEntrada>, LancamentoCaixaValidador>()
            .AddSingleton<IRotas, CaixaRotas>();
}
