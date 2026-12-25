namespace Maunz.Api.Modulos.Avisos;

/// <summary>
/// Chama o <see cref="Despachante"/> de tempos em tempos. Uma rodada que falhe (banco fora, tempo esgotado) só é
/// registrada: a próxima tenta de novo. Não há trava de agendamento para ficar presa; a divisão do trabalho entre
/// processos é do <c>SKIP LOCKED</c> do despachante.
/// </summary>
public sealed class EnvioDeAvisos(IServiceScopeFactory escopos, IConfiguration config, ILogger<EnvioDeAvisos> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        // "Avisos:Agendar" = false desliga o envio automático (testes, ou um processo só de API).
        if (!config.GetValue("Avisos:Agendar", true)) return;

        using var relogio = new PeriodicTimer(TimeSpan.FromSeconds(config.GetValue("Avisos:IntervaloSegundos", 20)));
        do
        {
            try
            {
                await using var escopo = escopos.CreateAsyncScope();
                await escopo.ServiceProvider.GetRequiredService<Despachante>().EnviarPendentesAsync(parar);
            }
            catch (Exception erro) when (!parar.IsCancellationRequested)
            {
                log.LogError(erro, "A rodada de avisos falhou; a próxima tenta de novo.");
            }
        }
        while (await relogio.WaitForNextTickAsync(parar));
    }
}
