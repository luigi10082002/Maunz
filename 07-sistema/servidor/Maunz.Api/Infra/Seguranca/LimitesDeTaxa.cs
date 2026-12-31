using System.Globalization;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Maunz.Api.Infra.Seguranca;

public sealed class Limite
{
    public int Permitidos { get; set; }
    public int JanelaSegundos { get; set; }
}

/// <summary>Seção <c>Limites</c>: quantos pedidos cada pessoa faz por janela de tempo.</summary>
public sealed class OpcoesDeLimite
{
    public Limite Arquivos { get; set; } = new() { Permitidos = 60, JanelaSegundos = 600 };
    public Limite Pedidos { get; set; } = new() { Permitidos = 30, JanelaSegundos = 600 };
    public Limite Dados { get; set; } = new() { Permitidos = 5, JanelaSegundos = 3600 };
    public Limite Copias { get; set; } = new() { Permitidos = 20, JanelaSegundos = 3600 };
}

/// <summary>
/// Limite de taxa das rotas caras (CA116), por pessoa, com o limitador do ASP.NET Core. A contagem fica na memória:
/// com mais de uma instância da API, cada uma conta a sua.
/// </summary>
public static class LimitesDeTaxa
{
    public const string Arquivos = "arquivos", Pedidos = "pedidos", Dados = "dados", Copias = "copias";

    public static IServiceCollection AddLimitesDeTaxa(this IServiceCollection servicos, IConfiguration config)
    {
        servicos.Configure<OpcoesDeLimite>(config.GetSection("Limites"));
        return servicos.AddRateLimiter(o =>
        {
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = RecusarAsync;
            Politica(o, Arquivos, x => x.Arquivos);
            Politica(o, Pedidos, x => x.Pedidos);
            Politica(o, Dados, x => x.Dados);
            Politica(o, Copias, x => x.Copias);
        });
    }

    private static void Politica(RateLimiterOptions o, string nome, Func<OpcoesDeLimite, Limite> escolher) =>
        o.AddPolicy(nome, http =>
        {
            var limite = escolher(http.RequestServices.GetRequiredService<IOptions<OpcoesDeLimite>>().Value);
            // O limitador roda depois da autorização: quem chega aqui tem "sub"; o endereço é só a reserva.
            var pessoa = http.User.FindFirstValue("sub") ?? http.Connection.RemoteIpAddress?.ToString() ?? "";
            return RateLimitPartition.GetFixedWindowLimiter(pessoa, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limite.Permitidos,
                Window = TimeSpan.FromSeconds(limite.JanelaSegundos),
                QueueLimit = 0,
            });
        });

    private static async ValueTask RecusarAsync(OnRejectedContext contexto, CancellationToken ct)
    {
        var http = contexto.HttpContext;
        var espera = contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var tempo) ? tempo : TimeSpan.FromMinutes(1);
        http.Response.Headers.RetryAfter = Math.Max(1, (int)Math.Ceiling(espera.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = "Muitas tentativas. Espere um pouco e tente de novo.",
            },
        });
    }
}
