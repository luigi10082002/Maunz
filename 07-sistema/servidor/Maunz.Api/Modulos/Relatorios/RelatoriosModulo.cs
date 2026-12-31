using Maunz.Api.Infra;
using Maunz.Api.Modulos.Relatorios.Entrega;

namespace Maunz.Api.Modulos.Relatorios;

public static class RelatoriosModulo
{
    public static IServiceCollection AddRelatorios(this IServiceCollection servicos) =>
        servicos.AddSingleton<IRotas, PainelRotas>().AddSingleton<IRotas, VendasRotas>()
            .AddSingleton<IRotas, PedidosDoPeriodoRotas>().AddSingleton<IRotas, ConsumoRotas>();
}
