using System.Security.Claims;
using System.Text.Json;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace Maunz.Api.Infra.Autenticacao;

public static class AutenticacaoExtensoes
{
    /// <summary>
    /// Valida o token do Keycloak (JWT Bearer) e cria uma política por papel do realm.
    /// Sem política na rota, vale a padrão: pessoa autenticada.
    /// </summary>
    public static IServiceCollection AddAutenticacaoMaunz(this IServiceCollection servicos, IConfiguration config)
    {
        var secao = config.GetSection("Autenticacao");

        servicos.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.Authority = secao["Authority"];
                o.RequireHttpsMetadata = secao.GetValue("ExigirHttps", true);
                o.MapInboundClaims = false;
                o.TokenValidationParameters.NameClaimType = "name";
                o.TokenValidationParameters.RoleClaimType = ClaimTypes.Role;
                // O token de acesso do Keycloak traz "account" como audiência; só confere se houver uma configurada.
                var audiencia = secao["Audiencia"];
                o.TokenValidationParameters.ValidateAudience = !string.IsNullOrWhiteSpace(audiencia);
                o.TokenValidationParameters.ValidAudience = audiencia;
                o.Events = new JwtBearerEvents { OnTokenValidated = c => { CopiarPapeisDoRealm(c.Principal); return Task.CompletedTask; } };
            });

        servicos.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicies();

        return servicos;
    }

    private static AuthorizationBuilder AddPolicies(this AuthorizationBuilder builder)
    {
        foreach (var papel in Enum.GetValues<PapelAcesso>())
            builder.AddPolicy(papel.Nome(), p => p.RequireRole(papel.Nome()));
        // Fornecedores e insumos: quem compra (estoque) e quem produz (papeleiro).
        builder.AddPolicy("papeleiro_ou_estoque", p => p.RequireRole(PapelAcesso.Papeleiro.Nome(), PapelAcesso.Estoque.Nome()));
        // Pedidos: o cliente entra, e o filtro do dono limita ao que é dele.
        builder.AddPolicy("cliente_ou_papeleiro", p => p.RequireRole(PapelAcesso.Cliente.Nome(), PapelAcesso.Papeleiro.Nome()));
        // Recebimentos: quem atende (papeleiro) e quem cuida do dinheiro (financeiro).
        builder.AddPolicy("papeleiro_ou_financeiro", p => p.RequireRole(PapelAcesso.Papeleiro.Nome(), PapelAcesso.Financeiro.Nome()));
        // Cobranças de um pedido: a equipe do dinheiro e o próprio cliente (o dono é conferido na rota).
        builder.AddPolicy("cliente_ou_papeleiro_ou_financeiro", p =>
            p.RequireRole(PapelAcesso.Cliente.Nome(), PapelAcesso.Papeleiro.Nome(), PapelAcesso.Financeiro.Nome()));
        // Painel: a equipe dos três módulos; cada papel recebe só os seus blocos (RN94).
        builder.AddPolicy("equipe_do_painel", p =>
            p.RequireRole(PapelAcesso.Papeleiro.Nome(), PapelAcesso.Estoque.Nome(), PapelAcesso.Financeiro.Nome()));
        return builder;
    }

    /// <summary>Transforma <c>realm_access.roles</c> do Keycloak em claims de papel.</summary>
    private static void CopiarPapeisDoRealm(ClaimsPrincipal? principal)
    {
        var json = principal?.FindFirst("realm_access")?.Value;
        if (json is null || principal?.Identity is not ClaimsIdentity identidade) return;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("roles", out var papeis)) return;
            foreach (var papel in papeis.EnumerateArray())
                if (papel.GetString() is { } nome) identidade.AddClaim(new Claim(ClaimTypes.Role, nome));
        }
        catch (JsonException)
        {
            // Claim malformada: a pessoa fica sem papéis.
        }
    }
}
