using Maunz.Api.Infra.Banco;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Maunz.Api.Testes.Apoio;

/// <summary>
/// Um PostgreSQL real por execução, dividido entre as classes, que rodam em paralelo. Cada teste pede o seu próprio banco, copiado de um banco modelo já migrado (uma vez por execução);
/// os testes das próprias migrações pedem um banco vazio.
/// </summary>
public sealed class BancoFixture : IAsyncLifetime
{
    // Sem fsync: o banco some no fim da execução, e o disco do WSL travava a criação dos bancos por mais de 15 s (timeout de conexão intermitente).
    private static readonly PostgreSqlContainer Container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off", "-c", "max_connections=300")
        .Build();

    /// <summary>O endereço do servidor visto de outro contêiner.</summary>
    public string EnderecoInterno => Container.IpAddress;

    private const string Modelo = "teste_modelo";
    private static readonly SemaphoreSlim Trava = new(1, 1); // CREATE DATABASE ... TEMPLATE não aceita outra conexão no modelo nem cópias ao mesmo tempo

    private static readonly Lazy<Task> Pronto = new(PrepararAsync);

    public Task InitializeAsync() => Pronto.Value;

    private static async Task PrepararAsync()
    {
        // Quem limpa o contêiner no fim é o Ryuk; isto é a reserva para quando ele está desligado.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Container.DisposeAsync().AsTask().Wait();
        await Container.StartAsync();
        await CriarVazioAsync(Modelo);
        var opcoes = new DbContextOptionsBuilder<MaunzDbContext>().UseNpgsql(Conexao(Modelo), MaunzDbContext.MapearEnums).Options;
        await using var contexto = new MaunzDbContext(opcoes);
        await contexto.MigrarAsync();
    }

    // O contêiner é das outras classes também: nada a derrubar aqui.
    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Um banco novo, com todas as migrações já aplicadas.</summary>
    public async Task<string> CriarBancoAsync()
    {
        var nome = "teste_" + Guid.NewGuid().ToString("N");
        await Trava.WaitAsync();
        try { await ExecutarAdminAsync($"CREATE DATABASE {nome} TEMPLATE {Modelo}"); }
        finally { Trava.Release(); }
        return Conexao(nome);
    }

    /// <summary>Um banco novo e vazio, para os testes que aplicam e revertem as migrações.</summary>
    public async Task<string> CriarBancoVazioAsync()
    {
        var nome = "teste_" + Guid.NewGuid().ToString("N");
        await CriarVazioAsync(nome);
        return Conexao(nome);
    }

    private static Task CriarVazioAsync(string nome) => ExecutarAdminAsync($"CREATE DATABASE {nome}");

    private static async Task ExecutarAdminAsync(string sql)
    {
        var admin = new NpgsqlConnectionStringBuilder(Container.GetConnectionString()) { Pooling = false }.ConnectionString;
        await using var conexao = new NpgsqlConnection(admin);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);
        await comando.ExecuteNonQueryAsync();
    }

    // Sem pool: cada banco de teste é usado uma vez e conexões ociosas somadas estourariam o max_connections do contêiner compartilhado.
    private static string Conexao(string banco) =>
        new NpgsqlConnectionStringBuilder(Container.GetConnectionString()) { Database = banco, Pooling = false, Timeout = 60, CommandTimeout = 60 }.ConnectionString;
}
