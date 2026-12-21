using Maunz.Api.Infra.Banco;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Maunz.Api.Testes;

[Collection(BancoColecao.Nome)]
public sealed class MigracaoTestes(BancoFixture banco)
{
    private async Task<MaunzDbContext> ContextoMigradoAsync()
    {
        var opcoes = new DbContextOptionsBuilder<MaunzDbContext>()
            .UseNpgsql(await banco.CriarBancoVazioAsync(), MaunzDbContext.MapearEnums).Options;
        var contexto = new MaunzDbContext(opcoes);
        await contexto.MigrarAsync();
        return contexto;
    }

    [Fact]
    public async Task Migracao_cria_as_tabelas_do_modulo_1()
    {
        await using var contexto = await ContextoMigradoAsync();

        var tabelas = await contexto.Database
            .SqlQuery<string>($"SELECT table_name AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public'")
            .ToListAsync();

        Assert.Contains("papelaria", tabelas);
        Assert.Contains("usuario", tabelas);
        Assert.Contains("usuario_papel", tabelas);
        Assert.Contains("auditoria", tabelas);
    }

    [Fact]
    public async Task Auditoria_recusa_update_delete_e_truncate()
    {
        await using var contexto = await ContextoMigradoAsync();
        var id = Guid.NewGuid();
        await contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO auditoria (id, tabela, registro_id, acao) VALUES ({id}, 'usuario', {Guid.NewGuid()}, 'criou')");

        var update = await Assert.ThrowsAsync<PostgresException>(() =>
            contexto.Database.ExecuteSqlAsync($"UPDATE auditoria SET tabela = 'outra' WHERE id = {id}"));
        var delete = await Assert.ThrowsAsync<PostgresException>(() =>
            contexto.Database.ExecuteSqlAsync($"DELETE FROM auditoria WHERE id = {id}"));
        var truncate = await Assert.ThrowsAsync<PostgresException>(() =>
            contexto.Database.ExecuteSqlAsync($"TRUNCATE auditoria"));

        Assert.Contains("só aceita inclusão", update.MessageText);
        Assert.Contains("só aceita inclusão", delete.MessageText);
        Assert.Contains("só aceita inclusão", truncate.MessageText);
    }

    [Fact]
    public async Task Email_e_unico_sem_diferenciar_maiusculas()
    {
        await using var contexto = await ContextoMigradoAsync();
        await contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO usuario (keycloak_sub, nome, email) VALUES ({Guid.NewGuid()}, 'A', 'ana@exemplo.com')");

        await Assert.ThrowsAsync<PostgresException>(() => contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO usuario (keycloak_sub, nome, email) VALUES ({Guid.NewGuid()}, 'B', 'ANA@exemplo.com')"));
    }
}
