namespace Maunz.Api.Modulos.Avisos;

public static class AvisosModulo
{
    public static IServiceCollection AddAvisos(this IServiceCollection servicos, IConfiguration config)
    {
        servicos.Configure<OpcoesEmail>(config.GetSection("Email"));
        servicos.AddScoped<Despachante>();
        servicos.AddHostedService<EnvioDeAvisos>();
        return servicos;
    }
}
