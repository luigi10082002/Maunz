using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using System.Runtime.CompilerServices;

namespace Maunz.Api.Testes;

/// <summary>Restrições das tabelas de cadastros (módulo 2), conferidas no PostgreSQL real.</summary>
[Collection(BancoColecao.Nome)]
public sealed class CadastrosBancoTestes(BancoFixture banco)
{
    private const string ViolaCheck = PostgresErrorCodes.CheckViolation;
    private const string ViolaUnico = PostgresErrorCodes.UniqueViolation;

    private async Task<MaunzDbContext> ContextoMigradoAsync() => (await ContextoMigradoAsync(await banco.CriarBancoAsync()));

    private static async Task<MaunzDbContext> ContextoMigradoAsync(string conexao)
    {
        var contexto = NovoContexto(conexao);
        await contexto.MigrarAsync();
        return contexto;
    }

    private static MaunzDbContext NovoContexto(string conexao) =>
        new(new DbContextOptionsBuilder<MaunzDbContext>().UseNpgsql(conexao, MaunzDbContext.MapearEnums).Options);

    private static Task<int> Sql(MaunzDbContext c, FormattableString comando) => c.Database.ExecuteSqlAsync(comando);

    private static async Task Recusa(string codigo, Task tarefa)
    {
        var erro = await Assert.ThrowsAsync<PostgresException>(() => tarefa);
        Assert.Equal(codigo, erro.SqlState);
    }

    private static Task<int> NovoInsumo(MaunzDbContext c, string nome, decimal custo = 1m, decimal minimo = 0m) =>
        Sql(c, $"INSERT INTO insumo (nome, unidade, custo_unitario, estoque_minimo) VALUES ({nome}, 'un'::unidade_medida, {custo}, {minimo})");

    [Fact]
    public async Task Insumo_recusa_custo_negativo_e_aceita_zero()
    {
        await using var c = await ContextoMigradoAsync();
        await NovoInsumo(c, "Zero", custo: 0m);
        await Recusa(ViolaCheck, NovoInsumo(c, "Negativo", custo: -0.0001m));
    }

    [Fact]
    public async Task Insumo_recusa_estoque_minimo_negativo_e_aceita_zero()
    {
        await using var c = await ContextoMigradoAsync();
        await NovoInsumo(c, "Zero", minimo: 0m);
        await Recusa(ViolaCheck, NovoInsumo(c, "Negativo", minimo: -1m));
    }

    [Fact]
    public async Task Insumo_recusa_nome_repetido_entre_ativos_sem_diferenciar_maiusculas()
    {
        await using var c = await ContextoMigradoAsync();
        await NovoInsumo(c, "Elástico chato 7 mm");
        await Recusa(ViolaUnico, NovoInsumo(c, "ELÁSTICO CHATO 7 MM"));
        await Recusa(ViolaUnico, NovoInsumo(c, "elástico chato 7 mm"));
    }

    [Fact]
    public async Task Insumo_aceita_nome_igual_ao_de_um_excluido()
    {
        await using var c = await ContextoMigradoAsync();
        await NovoInsumo(c, "Argola 14 mm");
        await Sql(c, $"UPDATE insumo SET excluido_em = now() WHERE nome = 'Argola 14 mm'");
        await NovoInsumo(c, "Argola 14 mm");
        Assert.Equal(1, await c.Insumos.CountAsync());
        Assert.Equal(2, await c.Insumos.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task Insumo_recusa_unidade_fora_do_enum()
    {
        await using var c = await ContextoMigradoAsync();
        await Recusa(PostgresErrorCodes.InvalidTextRepresentation,
            Sql(c, $"INSERT INTO insumo (nome, unidade) VALUES ('X', 'litro'::unidade_medida)"));
    }

    [Fact]
    public async Task Cliente_aceita_so_telefone_ou_so_email_e_recusa_sem_contato()
    {
        await using var c = await ContextoMigradoAsync();
        await Sql(c, $"INSERT INTO cliente (nome, telefone) VALUES ('Ana', '11999990000')");
        await Sql(c, $"INSERT INTO cliente (nome, email) VALUES ('Bia', 'bia@exemplo.com')");
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO cliente (nome) VALUES ('Sem contato')"));
    }

    [Fact]
    public async Task Cliente_recusa_nome_vazio_no_banco()
    {
        await using var c = await ContextoMigradoAsync();
        await Recusa(PostgresErrorCodes.NotNullViolation,
            Sql(c, $"INSERT INTO cliente (nome, telefone) VALUES (NULL, '11999990000')"));
    }

    [Fact]
    public async Task Cliente_recusa_email_repetido_entre_ativos_e_aceita_igual_a_excluido()
    {
        await using var c = await ContextoMigradoAsync();
        await Sql(c, $"INSERT INTO cliente (nome, email) VALUES ('Ana', 'ana@exemplo.com')");
        await Recusa(ViolaUnico, Sql(c, $"INSERT INTO cliente (nome, email) VALUES ('Outra', 'ANA@Exemplo.com')"));

        await Sql(c, $"UPDATE cliente SET excluido_em = now() WHERE email = 'ana@exemplo.com'");
        await Sql(c, $"INSERT INTO cliente (nome, email) VALUES ('Ana nova', 'ana@exemplo.com')");
    }

    [Fact]
    public async Task Cliente_aceita_varios_sem_email_e_cpf_e_opcional()
    {
        await using var c = await ContextoMigradoAsync();
        await Sql(c, $"INSERT INTO cliente (nome, telefone) VALUES ('A', '1')");
        await Sql(c, $"INSERT INTO cliente (nome, telefone, cpf) VALUES ('B', '2', '12345678909')");
        Assert.Equal(2, await c.Clientes.CountAsync());
    }

    [Theory]
    [InlineData("INSERT INTO cliente (nome, telefone) VALUES ('  ', '1')")]
    [InlineData("INSERT INTO cliente (nome, email) VALUES ('A', '')")]
    [InlineData("INSERT INTO cliente (nome, telefone) VALUES ('A', ' ')")]
    [InlineData("INSERT INTO cliente (nome, telefone, cpf) VALUES ('A', '1', '')")]
    [InlineData("INSERT INTO cliente (nome, telefone, cpf) VALUES ('A', '1', '123456789012')")]
    [InlineData("INSERT INTO fornecedor (nome) VALUES ('')")]
    [InlineData("INSERT INTO insumo (nome, unidade, custo_unitario) VALUES (' ', 'un', 1)")]
    public async Task Recusa_texto_obrigatorio_vazio_e_contato_ou_cpf_vazio(string sql)
    {
        await using var c = await ContextoMigradoAsync();
        await Assert.ThrowsAsync<PostgresException>(() => c.Database.ExecuteSqlRawAsync(sql));
    }

    [Fact]
    public async Task Fornecedor_aceita_prazo_zero_e_recusa_prazo_negativo_e_condicao_vazia()
    {
        await using var c = await ContextoMigradoAsync();
        await Sql(c, $"INSERT INTO fornecedor (nome, prazo_entrega_dias, condicao_pagamento) VALUES ('F0', 0, '30 dias')");
        await Sql(c, $"INSERT INTO fornecedor (nome) VALUES ('F1')");
        await Assert.ThrowsAsync<PostgresException>(() => Sql(c, $"INSERT INTO fornecedor (nome, prazo_entrega_dias) VALUES ('F2', -1)"));
        await Assert.ThrowsAsync<PostgresException>(() => Sql(c, $"INSERT INTO fornecedor (nome, condicao_pagamento) VALUES ('F3', '  ')"));
    }

    [Fact]
    public async Task Cliente_recusa_cpf_com_pontuacao_ou_tamanho_errado()
    {
        await using var c = await ContextoMigradoAsync();
        await Assert.ThrowsAsync<PostgresException>(() => Sql(c, $"INSERT INTO cliente (nome, telefone, cpf) VALUES ('C', '3', '1234567890')"));
        await Assert.ThrowsAsync<PostgresException>(() => Sql(c, $"INSERT INTO cliente (nome, telefone, cpf) VALUES ('D', '4', '1234567890a')"));
    }

    [Fact]
    public async Task Insumo_permite_um_so_fornecedor_preferido()
    {
        await using var c = await ContextoMigradoAsync();
        await NovoInsumo(c, "Papel");
        var insumo = await c.Insumos.Select(i => i.Id).SingleAsync();
        var f1 = Guid.NewGuid();
        var f2 = Guid.NewGuid();
        await Sql(c, $"INSERT INTO fornecedor (id, nome) VALUES ({f1}, 'F1'), ({f2}, 'F2')");

        await Sql(c, $"INSERT INTO insumo_fornecedor (insumo_id, fornecedor_id, preferido) VALUES ({insumo}, {f1}, true)");
        await Sql(c, $"INSERT INTO insumo_fornecedor (insumo_id, fornecedor_id, preferido) VALUES ({insumo}, {f2}, false)");
        await Recusa(ViolaUnico, Sql(c, $"UPDATE insumo_fornecedor SET preferido = true WHERE fornecedor_id = {f2}"));
    }

    [Fact]
    public async Task Insumo_fornecedor_recusa_ultimo_custo_negativo_e_par_repetido()
    {
        await using var c = await ContextoMigradoAsync();
        await NovoInsumo(c, "Papel");
        var insumo = await c.Insumos.Select(i => i.Id).SingleAsync();
        var f = Guid.NewGuid();
        await Sql(c, $"INSERT INTO fornecedor (id, nome) VALUES ({f}, 'F')");

        await Sql(c, $"INSERT INTO insumo_fornecedor (insumo_id, fornecedor_id, ultimo_custo) VALUES ({insumo}, {f}, 0)");
        await Recusa(ViolaUnico, Sql(c, $"INSERT INTO insumo_fornecedor (insumo_id, fornecedor_id) VALUES ({insumo}, {f})"));
        await Sql(c, $"DELETE FROM insumo_fornecedor");
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO insumo_fornecedor (insumo_id, fornecedor_id, ultimo_custo) VALUES ({insumo}, {f}, -1)"));
    }

    [Fact]
    public async Task Versao_precisa_ser_positiva()
    {
        await using var c = await ContextoMigradoAsync();
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO fornecedor (nome, versao) VALUES ('F', 0)"));
    }

    [Fact]
    public async Task Entidades_gravam_e_aplicam_o_filtro_de_exclusao_logica()
    {
        await using var c = await ContextoMigradoAsync();
        var agora = DateTimeOffset.UtcNow;
        var cliente = new Cliente("Ana", "ana@exemplo.com", null, null, null, null, agora);
        c.Add(cliente);
        c.Add(new Insumo("Fita", UnidadeMedida.M, 0.5m, 10m, null, agora));
        await c.SaveChangesAsync();

        cliente.Excluir(null, agora);
        await c.SaveChangesAsync();

        Assert.Equal(0, await c.Clientes.CountAsync());
        Assert.Equal(1, await c.Insumos.CountAsync());
        Assert.Equal(2, await c.Clientes.IgnoreQueryFilters().Select(x => x.Versao).SingleAsync());
    }

    [Fact]
    public async Task Versao_desatualizada_e_recusada_na_gravacao()
    {
        var conexao = await banco.CriarBancoAsync();
        await using var c1 = await ContextoMigradoAsync(conexao);
        var f = new Fornecedor("F", null, null, null, null, null, null, null, DateTimeOffset.UtcNow);
        c1.Add(f);
        await c1.SaveChangesAsync();

        await using var c2 = NovoContexto(conexao);
        var outra = await c2.Fornecedores.SingleAsync();
        outra.Excluir(null, DateTimeOffset.UtcNow);
        await c2.SaveChangesAsync();

        f.Excluir(null, DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => c1.SaveChangesAsync());
    }

    [Fact]
    public async Task Migracao_dos_cadastros_aplica_e_reverte_ate_a_inicial()
    {
        await using var c = await ContextoMigradoAsync(await banco.CriarBancoVazioAsync());
        var migrador = c.GetService<IMigrator>();
        const string sqlTabelas = "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public' AND table_name IN ('cliente','fornecedor','insumo','insumo_fornecedor')";

        Assert.Equal(4, await c.Database.SqlQuery<int>(FormattableStringFactory.Create(sqlTabelas)).SingleAsync());

        await migrador.MigrateAsync("20261220161333_Inicial");
        Assert.Equal(0, await c.Database.SqlQuery<int>(FormattableStringFactory.Create(sqlTabelas)).SingleAsync());
        Assert.Equal(0, await c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_type WHERE typname = 'unidade_medida'").SingleAsync());

        await migrador.MigrateAsync();
        Assert.Equal(4, await c.Database.SqlQuery<int>(FormattableStringFactory.Create(sqlTabelas)).SingleAsync());
    }
}
