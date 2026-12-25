using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Modulos.Pedidos.Entrega;

namespace Maunz.Api.Modulos.Pedidos;

public static class PedidosModulo
{
    public static IServiceCollection AddPedidos(this IServiceCollection servicos) =>
        servicos
            .AddSingleton<IValidator<PedidoEntrada>, PedidoValidador>()
            .AddSingleton<IValidator<ItensEntrada>, ItensValidador>()
            .AddSingleton<IRotas, PedidoRotas>()
            .AddSingleton<IRotas, PedidoFluxoRotas>()
            .AddSingleton<IRotas, PedidoSolicitacaoRotas>();
}
