using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Maunz.Api.Modulos.Privacidade.Aplicacao;

/// <summary>Seção <c>Keycloak:Administracao</c>: a conta de serviço, com o papel <c>manage-users</c> do realm.</summary>
public sealed class OpcoesKeycloakAdmin
{
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
}

public interface IContasNoKeycloak
{
    /// <summary>Falso se a conta continua lá (sem configuração ou falha): dá para repetir. Conta já removida é sucesso.</summary>
    Task<bool> RemoverAsync(Guid sub, CancellationToken ct);
}

/// <summary>Remove a conta pela Admin API do Keycloak. O realm sai de <c>Autenticacao:Authority</c>.</summary>
public sealed class ContasNoKeycloak(HttpClient http, IOptions<OpcoesKeycloakAdmin> opcoes, IConfiguration config,
    ILogger<ContasNoKeycloak> log) : IContasNoKeycloak
{
    private sealed record Token([property: JsonPropertyName("access_token")] string Acesso);

    public async Task<bool> RemoverAsync(Guid sub, CancellationToken ct)
    {
        var o = opcoes.Value;
        var realm = config["Autenticacao:Authority"]?.TrimEnd('/') ?? "";
        if (o.ClientId.Length == 0 || o.ClientSecret.Length == 0 || !realm.Contains("/realms/"))
        {
            log.LogWarning("Sem conta de serviço do Keycloak configurada: a conta {Sub} precisa ser removida.", sub);
            return false;
        }

        try
        {
            using var corpo = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = o.ClientId,
                ["client_secret"] = o.ClientSecret,
            });
            using var entrada = await http.PostAsync($"{realm}/protocol/openid-connect/token", corpo, ct);
            entrada.EnsureSuccessStatusCode();
            var token = (await entrada.Content.ReadFromJsonAsync<Token>(ct))!.Acesso;

            using var pedido = new HttpRequestMessage(HttpMethod.Delete, $"{realm.Replace("/realms/", "/admin/realms/")}/users/{sub}");
            pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var resposta = await http.SendAsync(pedido, ct);
            if (resposta.StatusCode != HttpStatusCode.NotFound) resposta.EnsureSuccessStatusCode();
            return true;
        }
        catch (Exception erro) when (!ct.IsCancellationRequested)
        {
            log.LogError(erro, "Não foi possível remover a conta {Sub} no Keycloak; repita a anonimização.", sub);
            return false;
        }
    }
}
