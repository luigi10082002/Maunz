using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Maunz.Api.Testes.Apoio;

/// <summary>Gera tokens no formato do Keycloak, assinados com uma chave só dos testes.</summary>
public static class GeradorDeToken
{
    public const string Emissor = "https://keycloak.teste/realms/maunz";

    public static readonly SymmetricSecurityKey Chave =
        new(Encoding.UTF8.GetBytes("chave-somente-dos-testes-com-32-bytes-ou-mais!"));

    public static string Gerar(Guid sub, string nome, string? email, params string[] papeis)
    {
        var claims = new Dictionary<string, object>
        {
            ["sub"] = sub.ToString(),
            ["name"] = nome,
            ["realm_access"] = new Dictionary<string, object> { ["roles"] = papeis },
        };
        if (email is not null) claims["email"] = email;

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Emissor,
            Claims = claims,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(Chave, SecurityAlgorithms.HmacSha256),
        });
    }
}
