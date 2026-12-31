using Maunz.Api.Infra;
using Maunz.Api.Modulos.Privacidade.Aplicacao;
using Maunz.Api.Modulos.Privacidade.Entrega;

namespace Maunz.Api.Modulos.Privacidade;

public static class PrivacidadeModulo
{
    public static IServiceCollection AddPrivacidade(this IServiceCollection servicos, IConfiguration config)
    {
        servicos.Configure<OpcoesKeycloakAdmin>(config.GetSection("Keycloak:Administracao"));
        servicos.AddHttpClient<IContasNoKeycloak, ContasNoKeycloak>(c => c.Timeout = TimeSpan.FromSeconds(10));
        return servicos.AddScoped<CopiaDosDados>().AddScoped<Anonimizacao>().AddSingleton<IRotas, DadosRotas>();
    }
}
