using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Modulos.Receber.Aplicacao;
using Maunz.Api.Modulos.Receber.Entrega;

namespace Maunz.Api.Modulos.Receber;

public static class ReceberModulo
{
    public static IServiceCollection AddReceber(this IServiceCollection servicos) =>
        servicos
            .AddSingleton<IValidator<FormaPagamentoEntrada>, FormaPagamentoValidador>()
            .AddSingleton<IRotas, FormaPagamentoRotas>()
            .AddSingleton<IValidator<RecebimentoEntrada>, RecebimentoValidador>()
            .AddSingleton<IRotas, RecebimentoRotas>()
            .AddSingleton<IRotas, TermosRotas>()
            .AddSingleton<IValidator<EstornoEntrada>, EstornoValidador>()
            .AddSingleton<IValidator<ValorDevolvidoEntrada>, DevolucaoValidador>()
            .AddSingleton<IRotas, EstornoEDevolucaoRotas>()
            .AddSingleton<IRotas, CobrancaListaRotas>()
            .AddScoped<LembreteDeSinal>()
            .AddHostedService<LembreteDiario>();
}
