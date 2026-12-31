using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Modulos.Estoque.Entrega;

namespace Maunz.Api.Modulos.Estoque;

public static class EstoqueModulo
{
    public static IServiceCollection AddEstoque(this IServiceCollection servicos) =>
        servicos
            .AddSingleton<IRotas, EstoqueRotas>()
            .AddSingleton<IValidator<MovimentoEntrada>, MovimentoValidador>()
            .AddSingleton<IValidator<EstornoDeMovimentoEntrada>, EstornoDeMovimentoValidador>()
            .AddSingleton<IRotas, MovimentoRotas>()
            .AddSingleton<IValidator<InventarioEntrada>, InventarioValidador>()
            .AddSingleton<IRotas, InventarioRotas>();
}
