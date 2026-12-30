using Maunz.Api.Infra;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Arquivos.Entrega;

namespace Maunz.Api.Modulos.Arquivos;

public static class ArquivosModulo
{
    public static IServiceCollection AddArquivos(this IServiceCollection servicos, IConfiguration config)
    {
        servicos.Configure<OpcoesArmazenamento>(config.GetSection("Armazenamento"));
        servicos.AddScoped<ExclusaoDeFotos>().AddHostedService<ExclusaoDiaria>();
        return servicos.AddSingleton<Armazenamento>().AddSingleton<IRotas, ArquivoRotas>();
    }
}
