using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Modulos.Compras.Entrega;

namespace Maunz.Api.Modulos.Compras;

public static class CompraModulo
{
    public static IServiceCollection AddCompras(this IServiceCollection servicos) =>
        servicos
            .AddSingleton<IValidator<CompraEntrada>, CompraValidador>()
            .AddSingleton<IRotas, CompraRotas>()
            .AddSingleton<IRotas, PedidoAoFornecedorRotas>();
}
