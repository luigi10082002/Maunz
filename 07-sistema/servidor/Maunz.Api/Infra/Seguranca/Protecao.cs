namespace Maunz.Api.Infra.Seguranca;

/// <summary>Cabeçalhos de segurança de toda resposta e a configuração obrigatória fora do desenvolvimento (RNF07).</summary>
public static class Protecao
{
    /// <summary>Fora do desenvolvimento a API não sobe sem HTTPS no provedor de login e sem audiência conferida no token.</summary>
    public static void ExigirConfiguracaoSegura(this WebApplication app)
    {
        if (app.Environment.IsDevelopment()) return;
        var secao = app.Configuration.GetSection("Autenticacao");
        if (!secao.GetValue("ExigirHttps", true))
            throw new InvalidOperationException("Autenticacao:ExigirHttps não pode ser falso fora do desenvolvimento.");
        if (secao["Authority"]?.StartsWith("https://", StringComparison.OrdinalIgnoreCase) != true)
            throw new InvalidOperationException("Autenticacao:Authority precisa ser um endereço https fora do desenvolvimento.");
        if (string.IsNullOrWhiteSpace(secao["Audiencia"]))
            throw new InvalidOperationException("Informe Autenticacao:Audiencia: fora do desenvolvimento a audiência do token é conferida.");
    }

    public static IApplicationBuilder UseCabecalhosDeSeguranca(this WebApplication app)
    {
        var hsts = !app.Environment.IsDevelopment(); // no desenvolvimento prenderia o localhost em HTTPS
        return app.Use((http, proximo) =>
        {
            // Na hora de enviar: vale também para erro, 401 e 429.
            http.Response.OnStarting(() =>
            {
                var c = http.Response.Headers;
                c.XContentTypeOptions = "nosniff";
                c.XFrameOptions = "DENY";
                c.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
                c["Referrer-Policy"] = "no-referrer";
                if (hsts) c.StrictTransportSecurity = "max-age=31536000";
                // Resposta de quem está conectado tem dado pessoal: não fica em cache.
                if (http.User.Identity?.IsAuthenticated == true && c.CacheControl.Count == 0) c.CacheControl = "no-store";
                return Task.CompletedTask;
            });
            return proximo(http);
        });
    }
}
