using System.Collections;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Maunz.Api.Infra.Seguranca;

/// <summary>
/// Rede de proteção do log (RNF10): e-mail, CPF e telefone saem trocados, também os que vierem dentro de uma exceção.
/// Texto livre do cliente não se reconhece por padrão: a regra do código é logar só ids.
/// </summary>
public static partial class LogSemDadoPessoal
{
    private const string Trocado = "[dado pessoal]";

    // "%40" cobre o e-mail numa query string.
    [GeneratedRegex(@"[\p{L}\p{N}._+\-]+(@|%40)[\p{L}\p{N}\-]+(\.[\p{L}\p{N}\-]+)+", RegexOptions.IgnoreCase)]
    private static partial Regex Email();

    // Os limites (?<![\w-]) e (?![\w-]) deixam os ids (GUID) em paz.
    [GeneratedRegex(@"(?<![\w-])(\d{3}\.?\d{3}\.?\d{3}-?\d{2}|(\+?55\s?)?(\(\d{2}\)|\d{2})\s?9?\d{4}[\s\-]?\d{4})(?![\w-])")]
    private static partial Regex CpfOuTelefone();

    public static string Redigir(string texto) => CpfOuTelefone().Replace(Email().Replace(texto, Trocado), Trocado);

    /// <summary>Põe o filtro na frente de todos os destinos do log, os de agora e os que vierem.</summary>
    public static IServiceCollection AddLogSemDadoPessoal(this IServiceCollection servicos) =>
        servicos.Replace(ServiceDescriptor.Singleton<ILoggerFactory>(sp => new Fabrica(new LoggerFactory(
            sp.GetServices<ILoggerProvider>(),
            sp.GetRequiredService<IOptionsMonitor<LoggerFilterOptions>>(),
            sp.GetService<IOptions<LoggerFactoryOptions>>(),
            sp.GetService<IExternalScopeProvider>()))));

    private sealed class Fabrica(ILoggerFactory interna) : ILoggerFactory
    {
        public ILogger CreateLogger(string categoryName) => new Filtro(interna.CreateLogger(categoryName));
        public void AddProvider(ILoggerProvider provider) => interna.AddProvider(provider);
        public void Dispose() => interna.Dispose();
    }

    private sealed class Filtro(ILogger interno) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => interno.BeginScope(new EscopoRedigido(state));
        public bool IsEnabled(LogLevel logLevel) => interno.IsEnabled(logLevel);

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!interno.IsEnabled(logLevel)) return;
            var texto = formatter(state, exception);
            var limpo = Redigir(texto);
            var erro = exception?.ToString();
            var erroLimpo = erro is null ? null : Redigir(erro);
            // Sem nada a esconder, segue como veio, com os campos estruturados.
            if (limpo == texto && erroLimpo == erro) interno.Log(logLevel, eventId, state, exception, formatter);
            else interno.Log(logLevel, eventId, limpo, erroLimpo is null ? null : new ExcecaoRedigida(erroLimpo), static (t, _) => t);
        }
    }

    // Redige só quando o destino lê o escopo: com os escopos desligados não custa nada.
    private sealed class EscopoRedigido(object estado) : IReadOnlyList<KeyValuePair<string, object?>>
    {
        private KeyValuePair<string, object?>[]? _pares;
        private KeyValuePair<string, object?>[] Pares => _pares ??=
            estado is IEnumerable<KeyValuePair<string, object?>> pares ? [.. pares.Select(Limpar)] : [];

        public int Count => Pares.Length;
        public KeyValuePair<string, object?> this[int index] => Pares[index];
        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => Pares.AsEnumerable().GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public override string ToString() => Redigir(estado.ToString() ?? "");

        // O que não muda segue com o objeto e o tipo originais.
        private static KeyValuePair<string, object?> Limpar(KeyValuePair<string, object?> par)
        {
            var texto = par.Value?.ToString();
            if (texto is null) return par;
            var limpo = Redigir(texto);
            return limpo == texto ? par : new(par.Key, limpo);
        }
    }

    private sealed class ExcecaoRedigida(string texto) : Exception(texto)
    {
        public override string ToString() => Message;
    }
}
