using Testcontainers.PostgreSql;

namespace Maunz.Api.Testes.Apoio;

/// <summary>Um PostgreSQL real por execução. Cada teste pede o seu próprio banco, criado do zero.</summary>
public sealed class BancoFixture : IAsyncLifetime
{
    // Sem fsync: o banco some no fim da execução, e o disco do WSL travava a criação dos bancos por mais de 15 s (timeout de conexão intermitente).
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine")
        .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off")
        .Build();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public async Task<string> CriarBancoAsync()
    {
        var nome = "teste_" + Guid.NewGuid().ToString("N");
        var admin = new Npgsql.NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Pooling = false }.ConnectionString;
        await using var conexao = new Npgsql.NpgsqlConnection(admin);
        await conexao.OpenAsync();
        await using var comando = new Npgsql.NpgsqlCommand($"CREATE DATABASE {nome}", conexao);
        await comando.ExecuteNonQueryAsync();
        // Sem pool: cada banco de teste é usado uma vez e conexões ociosas somadas estourariam o max_connections (100) do contêiner compartilhado.
        return new Npgsql.NpgsqlConnectionStringBuilder(_container.GetConnectionString()) { Database = nome, Pooling = false, Timeout = 60, CommandTimeout = 60 }.ConnectionString;
    }
}

[CollectionDefinition(Nome)]
public sealed class BancoColecao : ICollectionFixture<BancoFixture>
{
    public const string Nome = "banco";
}
