using Maunz.Api.Infra;
using Maunz.Api.Infra.Autenticacao;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Infra.Seguranca;
using Maunz.Api.Modulos.Arquivos;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Avisos;
using Maunz.Api.Modulos.Cadastros;
using Maunz.Api.Modulos.Compras;
using Maunz.Api.Modulos.Pagar;
using Maunz.Api.Modulos.Estoque;
using Maunz.Api.Modulos.Pedidos;
using Maunz.Api.Modulos.Privacidade;
using Maunz.Api.Modulos.Producao;
using Maunz.Api.Modulos.Receber;
using Maunz.Api.Modulos.Relatorios;
using Maunz.Api.Modulos.Usuarios;
using Maunz.Api.Modulos.Usuarios.Aplicacao;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddScoped<UsuarioAtual>();
builder.Services.AddScoped<RastroInterceptor>();
builder.Services.AddDbContext<MaunzDbContext>((sp, o) => o
    .UseNpgsql(config.GetConnectionString("Maunz"), MaunzDbContext.MapearEnums)
    .AddInterceptors(sp.GetRequiredService<RastroInterceptor>()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddAutenticacaoMaunz(config);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddHealthChecks();
builder.Services.AddUsuarios();
builder.Services.AddCadastros();
builder.Services.AddPedidos();
builder.Services.AddReceber();
builder.Services.AddCompras();
builder.Services.AddPagar();
builder.Services.AddEstoque();
builder.Services.AddProducao();
builder.Services.AddRelatorios();
builder.Services.AddArquivos(config);
builder.Services.AddPrivacidade(config);
builder.Services.AddAvisos(config);
builder.Services.AddLimitesDeTaxa(config);
builder.Services.AddLogSemDadoPessoal();
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(config.GetSection("Cors:Origens").Get<string[]>() ?? [])
        .AllowAnyHeader().AllowAnyMethod()
        .WithExposedHeaders("Retry-After"))); // o site lê a espera do 429

var app = builder.Build();
app.ExigirConfiguracaoSegura();

if (config.GetValue<bool>("Banco:MigrarAoIniciar"))
{
    await using var escopo = app.Services.CreateAsyncScope();
    await escopo.ServiceProvider.GetRequiredService<MaunzDbContext>().MigrarAsync();
}

// Passo da restauração de cópias (RNF09): roda a exclusão de fotos uma vez e sai, sem abrir a API.
if (args is ["apagar-fotos-vencidas"])
{
    await using var escopo = app.Services.CreateAsyncScope();
    var fotos = await escopo.ServiceProvider.GetRequiredService<ExclusaoDeFotos>().ApagarVencidasAsync(default);
    app.Logger.LogInformation("Fotos vencidas: {Total}.", fotos);
    return;
}

app.UseCabecalhosDeSeguranca();
app.UseExceptionHandler(erro => erro.Run(async http =>
{
    var excecao = http.Features.Get<IExceptionHandlerFeature>()?.Error;
    // Corpo malformado ou vazio chega como BadHttpRequestException, que já traz o status certo (400).
    var (status, titulo) = excecao switch
    {
        TokenInvalidoException => (StatusCodes.Status400BadRequest, excecao.Message),
        ContaExcluidaException => (StatusCodes.Status403Forbidden, excecao.Message),
        EmailJaTemContaException => (StatusCodes.Status409Conflict, excecao.Message),
        BadHttpRequestException pedido => (pedido.StatusCode, "Pedido inválido."),
        _ when BancoOcupado(excecao) => (StatusCodes.Status503ServiceUnavailable, "O sistema está ocupado. Tente de novo em instantes."),
        _ => (StatusCodes.Status500InternalServerError, "Erro inesperado."),
    };
    http.Response.StatusCode = status;
    if (status == StatusCodes.Status503ServiceUnavailable) http.Response.Headers.RetryAfter = "5";
    await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
    {
        HttpContext = http,
        ProblemDetails = { Status = status, Title = titulo },
    });
}));
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter(); // depois da autorização: conta por pessoa conectada

app.MapHealthChecks("/saude").AllowAnonymous();
app.MapOpenApi().AllowAnonymous();
foreach (var rotas in app.Services.GetServices<IRotas>()) rotas.Mapear(app);

app.Run();

// O EF embrulha a falha passageira em outras exceções: procura na cadeia o tempo esgotado, no cliente ou no banco.
static bool BancoOcupado(Exception? erro) => erro switch
{
    null => false,
    TimeoutException => true,
    Npgsql.PostgresException { SqlState: Npgsql.PostgresErrorCodes.QueryCanceled or Npgsql.PostgresErrorCodes.LockNotAvailable } => true,
    _ => BancoOcupado(erro.InnerException),
};

public partial class Program;
