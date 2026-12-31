using Maunz.Api.Infra;
using Maunz.Api.Modulos.Producao.Entrega;

namespace Maunz.Api.Modulos.Producao;

public static class ProducaoModulo
{
    public static IServiceCollection AddProducao(this IServiceCollection servicos) =>
        servicos.AddSingleton<IRotas, ProducaoRotas>();
}
