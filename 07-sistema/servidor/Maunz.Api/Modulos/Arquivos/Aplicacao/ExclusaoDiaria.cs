namespace Maunz.Api.Modulos.Arquivos.Aplicacao;

/// <summary>Roda a <see cref="ExclusaoDeFotos"/> ao subir e depois uma vez por dia. A rodada que falhe fica para a seguinte.</summary>
public sealed class ExclusaoDiaria(IServiceScopeFactory escopos, IConfiguration config, TimeProvider tempo, ILogger<ExclusaoDiaria> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        // A mesma chave do envio de avisos desliga as tarefas em segundo plano (testes, ou um processo só de API).
        if (!config.GetValue("Avisos:Agendar", true)) return;

        using var relogio = new PeriodicTimer(TimeSpan.FromDays(1), tempo);
        do
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                await escopo.ServiceProvider.GetRequiredService<ExclusaoDeFotos>().ApagarVencidasAsync(parar);
            }
            catch (Exception erro) when (!parar.IsCancellationRequested)
            {
                log.LogError(erro, "A rodada de exclusão de fotos falhou; a próxima tenta de novo.");
            }
        }
        while (await relogio.WaitForNextTickAsync(parar));
    }
}
