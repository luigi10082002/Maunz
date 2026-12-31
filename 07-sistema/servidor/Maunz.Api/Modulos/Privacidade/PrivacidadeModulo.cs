using Maunz.Api.Infra;
using Maunz.Api.Modulos.Privacidade.Aplicacao;
using Maunz.Api.Modulos.Privacidade.Entrega;

namespace Maunz.Api.Modulos.Privacidade;

public static class PrivacidadeModulo
{
    public static IServiceCollection AddPrivacidade(this IServiceCollection servicos) =>
        servicos.AddScoped<CopiaDosDados>().AddSingleton<IRotas, DadosRotas>();
}
