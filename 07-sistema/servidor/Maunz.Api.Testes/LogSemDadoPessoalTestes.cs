using Maunz.Api.Infra.Seguranca;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Maunz.Api.Testes;

/// <summary>BUG02 (RN119, CA117): o dado pessoal também sai dos escopos do log.</summary>
public class LogSemDadoPessoalTestes
{
    private sealed record Escopo(string Texto, KeyValuePair<string, object?>[] Pares);

    // Como um destino com escopo externo: em cada linha lê o texto e os pares de todos os escopos.
    private sealed class Captura : ILoggerProvider, ILogger, ISupportExternalScope
    {
        private IExternalScopeProvider? _escopos;
        public List<Escopo> Escopos { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _escopos = scopeProvider;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Escopos.Clear();
            _escopos!.ForEachScope(static (escopo, lista) => lista.Add(new(
                escopo?.ToString() ?? "",
                escopo is IEnumerable<KeyValuePair<string, object?>> pares ? [.. pares] : [])), Escopos);
        }
        public void Dispose() { }
    }

    private static ILogger Criar(Captura captura) => new ServiceCollection()
        .AddLogging(b => b.AddProvider(captura))
        .AddLogSemDadoPessoal()
        .BuildServiceProvider()
        .GetRequiredService<ILogger<LogSemDadoPessoalTestes>>();

    [Fact]
    public void escopo_com_email_sai_redigido()
    {
        var captura = new Captura();
        var log = Criar(captura);

        using (log.BeginScope("Cliente {Email} {Telefone}", "ana@exemplo.com", "(11) 98765-4321"))
        using (log.BeginScope(new { Email = "ana@exemplo.com" }))
        using (log.BeginScope(new Dictionary<string, object> { ["Cpf"] = "123.456.789-09", ["Id"] = 7 }))
            log.LogInformation("Pedido {Id}", 7);

        Assert.Equal(3, captura.Escopos.Count);
        var tudo = string.Join('\n', captura.Escopos.Select(e =>
            e.Texto + " " + string.Join(' ', e.Pares.Select(p => $"{p.Key}={p.Value}"))));
        foreach (var dado in new[] { "ana@exemplo.com", "98765-4321", "123.456.789-09" })
            Assert.DoesNotContain(dado, tudo);
        foreach (var chave in new[] { "Email", "Cpf", "Id" })
            Assert.Contains(chave, tudo);
    }

    [Fact]
    public void escopo_sem_dado_pessoal_segue_igual()
    {
        var captura = new Captura();
        var log = Criar(captura);
        var id = Guid.Parse("12345678-1234-1234-1234-123456789012");
        var caminho = $"/api/v1/pedidos/{id}";

        using (log.BeginScope("Pedido {Id} em {RequestPath}", id, caminho))
        {
            log.LogInformation("dentro");
            var escopo = Assert.Single(captura.Escopos);
            Assert.Equal($"Pedido {id} em {caminho}", escopo.Texto);
            Assert.Equal(id, Assert.IsType<Guid>(escopo.Pares.Single(p => p.Key == "Id").Value));
            Assert.Equal(caminho, Assert.IsType<string>(escopo.Pares.Single(p => p.Key == "RequestPath").Value));
        }

        log.LogInformation("fora");
        Assert.Empty(captura.Escopos);
    }
}
