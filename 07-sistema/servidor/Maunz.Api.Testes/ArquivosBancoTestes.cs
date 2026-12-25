using Maunz.Api.Infra.Banco;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Restrições e reversão das tabelas de arquivos (S4 P7, CA50).</summary>
[Collection(BancoColecao.Nome)]
public sealed class ArquivosBancoTestes(BancoFixture banco)
{
    private async Task<MaunzDbContext> ContextoAsync()
    {
        var c = new MaunzDbContext(new DbContextOptionsBuilder<MaunzDbContext>().UseNpgsql(await banco.CriarBancoAsync(), MaunzDbContext.MapearEnums).Options);
        await c.MigrarAsync();
        return c;
    }

    private static async Task RecusaAsync(string codigo, Task tarefa) =>
        Assert.Equal(codigo, (await Assert.ThrowsAsync<PostgresException>(() => tarefa)).SqlState);

    [Fact]
    public async Task Tabelas_aceitam_o_valido_e_recusam_o_invalido()
    {
        await using var c = await ContextoAsync();
        var usuario = Guid.NewGuid();
        var arquivo = Guid.NewGuid();
        await c.Database.ExecuteSqlAsync($"INSERT INTO usuario (id, keycloak_sub, nome, email) VALUES ({usuario}, {Guid.NewGuid()}, 'A', 'a@exemplo.com')");
        Task<int> Arquivo(Guid id, Guid dono, string chave, long tamanho, string tipo = "foto") => c.Database.ExecuteSqlAsync(
            $"INSERT INTO arquivo (id, usuario_id, tipo, chave, mime, tamanho_bytes) VALUES ({id}, {dono}, {tipo}::tipo_arquivo, {chave}, 'image/jpeg', {tamanho})");

        await Arquivo(arquivo, usuario, "fotos/a.jpg", 1);

        await RecusaAsync(PostgresErrorCodes.CheckViolation, Arquivo(Guid.NewGuid(), usuario, "fotos/b.jpg", 0));
        await RecusaAsync(PostgresErrorCodes.UniqueViolation, Arquivo(Guid.NewGuid(), usuario, "fotos/a.jpg", 1));
        await RecusaAsync(PostgresErrorCodes.ForeignKeyViolation, Arquivo(Guid.NewGuid(), Guid.NewGuid(), "fotos/c.jpg", 1));
        await RecusaAsync(PostgresErrorCodes.InvalidTextRepresentation, Arquivo(Guid.NewGuid(), usuario, "fotos/d.jpg", 1, "video"));
        await RecusaAsync(PostgresErrorCodes.ForeignKeyViolation,
            c.Database.ExecuteSqlAsync($"INSERT INTO item_arquivo (item_id, arquivo_id) VALUES ({Guid.NewGuid()}, {arquivo})"));
        await RecusaAsync(PostgresErrorCodes.ForeignKeyViolation,
            c.Database.ExecuteSqlAsync($"INSERT INTO solicitacao_arquivo (solicitacao_id, arquivo_id) VALUES ({Guid.NewGuid()}, {arquivo})"));
    }

    [Fact]
    public async Task Migracao_dos_arquivos_reverte_e_reaplica()
    {
        await using var c = await ContextoAsync();
        var migrador = c.GetService<IMigrator>();
        Task<List<string>> Tabelas() => c.Database.SqlQuery<string>(
            $"SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public' AND table_name LIKE '%arquivo'").ToListAsync();

        var anteriores = c.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_Arquivos")).ToList();
        await migrador.MigrateAsync(anteriores[^1]);
        Assert.Empty(await Tabelas());
        Assert.Empty(await c.Database.SqlQuery<string>($"SELECT typname AS \"Value\" FROM pg_type WHERE typname = 'tipo_arquivo'").ToListAsync());

        await migrador.MigrateAsync();
        Assert.Equal(["arquivo", "item_arquivo", "solicitacao_arquivo"], (await Tabelas()).Order());
    }
}
