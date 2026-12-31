using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Maunz.Api.Testes.Apoio;

/// <summary>A API inteira, com o banco do teste e a chave de teste no lugar do Keycloak.</summary>
public sealed class ApiFactory(string conexao, TimeProvider? relogio = null, Dictionary<string, string?>? extra = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Maunz"] = conexao,
            ["Autenticacao:Authority"] = "",
            ["Banco:MigrarAoIniciar"] = "true",
            ["Avisos:Agendar"] = "false", // sem envio automático, salvo no teste que pedir em "extra"
            // Folga no limite de taxa: só o teste dele o aperta, em "extra".
            ["Limites:Arquivos:Permitidos"] = "100000",
            ["Limites:Pedidos:Permitidos"] = "100000",
            ["Limites:Dados:Permitidos"] = "100000",
            ["Limites:Copias:Permitidos"] = "100000",
        }).AddInMemoryCollection(extra ?? []));

        builder.ConfigureServices(servicos =>
        {
            if (relogio is not null) servicos.AddSingleton(relogio);
            servicos.AddSingleton<IRotas, RotasDeTeste>();
            servicos.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, o =>
            {
                o.Configuration = new OpenIdConnectConfiguration { Issuer = GeradorDeToken.Emissor }; // evita buscar o discovery
                o.TokenValidationParameters.IssuerSigningKey = GeradorDeToken.Chave;
                o.TokenValidationParameters.ValidIssuer = GeradorDeToken.Emissor;
            });
        });
    }

    public HttpClient ClienteCom(string token)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return cliente;
    }

    public async Task<T> NoBancoAsync<T>(Func<MaunzDbContext, Task<T>> consulta)
    {
        await using var escopo = Services.CreateAsyncScope();
        return await consulta(escopo.ServiceProvider.GetRequiredService<MaunzDbContext>());
    }

    /// <summary>Rota só dos testes, para provar a política por papel.</summary>
    private sealed class RotasDeTeste : IRotas
    {
        public void Mapear(IEndpointRouteBuilder rotas) =>
            rotas.MapGet("/teste/papeleiro", () => Results.Ok()).RequireAuthorization("papeleiro");
    }
}
