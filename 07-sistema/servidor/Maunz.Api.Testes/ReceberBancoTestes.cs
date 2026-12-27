using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Maunz.Api.Testes;

[Collection(BancoColecao.Nome)]
public sealed class ReceberBancoTestes(BancoFixture banco)
{
    private const string Recusado = "P0001"; // RAISE EXCEPTION dos gatilhos
    private static readonly DateTimeOffset Agora = DateTimeOffset.UtcNow;
    private static readonly DateOnly Hoje = new(2027, 1, 20);

    private static async Task<MaunzDbContext> ContextoAsync(string conexao)
    {
        var c = new MaunzDbContext(new DbContextOptionsBuilder<MaunzDbContext>().UseNpgsql(conexao, MaunzDbContext.MapearEnums).Options);
        await c.MigrarAsync();
        return c;
    }

    private sealed record Base(Guid Usuario, Guid Pedido, Guid Conta);

    private static async Task<Base> SemearAsync(MaunzDbContext c)
    {
        var usuario = new Usuario(Guid.NewGuid(), "Ana", "ana@exemplo.com", Agora);
        var cliente = new Cliente("Ana", "ana@exemplo.com", null, null, null, null, Agora);
        c.AddRange(usuario, cliente);
        await c.SaveChangesAsync();
        var pedido = new Pedido(cliente.Id, CanalPedido.Site, usuario.Id, Agora);
        var conta = new ContaReceber(pedido.Id, TipoCobranca.Sinal, 40m, null, usuario.Id, Agora);
        c.AddRange(pedido, conta);
        await c.SaveChangesAsync();
        return new(usuario.Id, pedido.Id, conta.Id);
    }

    private async Task<(MaunzDbContext, Base, Recebimento)> ComRecebimentoAsync()
    {
        var c = await ContextoAsync(await banco.CriarBancoAsync());
        var b = await SemearAsync(c);
        var recebimento = new Recebimento(b.Conta, 40m, FormaRecebimento.Pix, 1, Hoje, "k1", b.Usuario, Agora);
        c.Add(recebimento);
        await c.SaveChangesAsync();
        return (c, b, recebimento);
    }

    private static async Task Recusa(string estado, Task<int> comando, string? restricao = null)
    {
        var erro = await Assert.ThrowsAsync<PostgresException>(() => comando);
        Assert.Equal(estado, erro.SqlState);
        if (restricao is not null) Assert.Equal(restricao, erro.ConstraintName);
    }

    // CA101
    [Fact]
    public async Task migracao_aplica_reverte()
    {
        await using var c = await ContextoAsync(await banco.CriarBancoVazioAsync());
        var migrador = c.GetService<IMigrator>();
        var anterior = c.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_ContasReceber")).Last();
        async Task<(int, int, int, int)> Contar() => (
            await c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public' AND table_name IN ('forma_pagamento','recebimento','devolucao')").SingleAsync(),
            await c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_type WHERE typname IN ('forma_recebimento','causa_devolucao')").SingleAsync(),
            await c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_proc WHERE proname = 'recebimento_so_estorno'").SingleAsync(),
            await c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'papelaria' AND column_name = 'texto_termos'").SingleAsync());

        await migrador.MigrateAsync(anterior);
        Assert.Equal((0, 0, 0, 0), await Contar());

        await migrador.MigrateAsync();
        Assert.Equal((3, 2, 1, 1), await Contar());
    }

    // CA101
    [Fact]
    public async Task formas_semeadas()
    {
        await using var c = await ContextoAsync(await banco.CriarBancoAsync());

        var formas = await c.FormasPagamento.AsNoTracking().OrderBy(f => f.Forma).ToListAsync();

        Assert.Equal(Enum.GetValues<FormaRecebimento>(), formas.Select(f => f.Forma));
        Assert.All(formas, f => Assert.Equal((true, (short)1), (f.Ativo, f.MaximoParcelas)));
        Assert.Equal("", (await c.Papelarias.AsNoTracking().SingleAsync()).TextoTermos);
    }

    [Fact]
    public async Task Migracao_passa_pedido_sem_sinal_a_sinal_pago_com_historico()
    {
        await using var c = await ContextoAsync(await banco.CriarBancoVazioAsync());
        var migrador = c.GetService<IMigrator>();
        await migrador.MigrateAsync(c.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_ContasReceber")).Last());
        var (semSinal, comSinal) = (Guid.NewGuid(), Guid.NewGuid());
        await c.Database.ExecuteSqlAsync($"INSERT INTO cliente (nome, telefone) VALUES ('Balcão', '1')");
        await c.Database.ExecuteSqlAsync($"INSERT INTO usuario (keycloak_sub, nome, email) VALUES (gen_random_uuid(), 'a', 'a@x.com')");
        foreach (var (id, percentual) in new[] { (semSinal, 0m), (comSinal, 50m) })
        {
            await c.Database.ExecuteSqlAsync($"INSERT INTO pedido (id, cliente_id, status) SELECT {id}, id, 'aguardando_sinal' FROM cliente");
            await c.Database.ExecuteSqlAsync($"INSERT INTO pedido_versao (pedido_id, numero, criado_por, total, percentual_sinal) SELECT {id}, 1, id, 50, {percentual} FROM usuario");
            await c.Database.ExecuteSqlAsync($"UPDATE pedido SET versao_vigente_id = (SELECT id FROM pedido_versao WHERE pedido_id = {id}) WHERE id = {id}");
        }

        await migrador.MigrateAsync();

        var pedidos = await c.Pedidos.AsNoTracking().ToDictionaryAsync(p => p.Id, p => (p.Status, p.Versao));
        Assert.Equal((StatusPedido.SinalPago, 2), pedidos[semSinal]);
        Assert.Equal((StatusPedido.AguardandoSinal, 1), pedidos[comSinal]);
        var historico = await c.Historicos.AsNoTracking().SingleAsync();
        Assert.Equal((semSinal, StatusPedido.AguardandoSinal, StatusPedido.SinalPago), (historico.PedidoId, historico.De!.Value, historico.Para));

        // CA101: o Down devolve o pedido a "Aguardando sinal" com nova linha no histórico.
        await migrador.MigrateAsync(c.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_ContasReceber")).Last());
        Assert.Equal("aguardando_sinal,3", await c.Database.SqlQuery<string>($"SELECT status::text || ',' || versao AS \"Value\" FROM pedido WHERE id = {semSinal}").SingleAsync());
        Assert.Equal("aguardando_sinal,1", await c.Database.SqlQuery<string>($"SELECT status::text || ',' || versao AS \"Value\" FROM pedido WHERE id = {comSinal}").SingleAsync());
        Assert.Equal(2, await c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM historico_status WHERE pedido_id = {semSinal}").SingleAsync());
    }

    // CA102
    [Fact]
    public async Task banco_recusa_delete()
    {
        var (c, b, _) = await ComRecebimentoAsync();
        await using var __ = c;
        c.Add(new Devolucao(b.Pedido, 10m, FormaRecebimento.Pix, Hoje, CausaDevolucao.Excedente, 0m, "pago a mais", "d1", b.Usuario, Agora));
        await c.SaveChangesAsync();

        await Recusa(Recusado, c.Database.ExecuteSqlAsync($"DELETE FROM recebimento"));
        await Recusa(Recusado, c.Database.ExecuteSqlAsync($"TRUNCATE recebimento"));
        await Recusa(Recusado, c.Database.ExecuteSqlAsync($"DELETE FROM devolucao"));
        await Recusa(Recusado, c.Database.ExecuteSqlAsync($"UPDATE devolucao SET valor = 1"));
        await Recusa(Recusado, c.Database.ExecuteSqlAsync($"TRUNCATE devolucao"));
    }

    // CA102
    [Fact]
    public async Task banco_recusa_alterar_valor()
    {
        var (c, b, _) = await ComRecebimentoAsync();
        await using var __ = c;

        await Recusa(Recusado, c.Database.ExecuteSqlAsync($"UPDATE recebimento SET valor = 1"));
        // Nem junto do estorno.
        await Recusa(Recusado, c.Database.ExecuteSqlAsync($"UPDATE recebimento SET valor = 1, estornado_em = now(), estornado_por = {b.Usuario}, motivo_estorno = 'engano'"));
        Assert.Equal(40m, (await c.Recebimentos.AsNoTracking().SingleAsync()).Valor);
    }

    // CA102
    [Fact]
    public async Task banco_aceita_estorno_uma_vez()
    {
        var (c, b, _) = await ComRecebimentoAsync();
        await using var __ = c;
        Task<int> Estornar(string? motivo) => c.Database.ExecuteSqlAsync(
            $"UPDATE recebimento SET estornado_em = now(), estornado_por = {b.Usuario}, motivo_estorno = {motivo}");

        await Recusa(PostgresErrorCodes.CheckViolation, Estornar(null), "ck_recebimento_motivo_estorno");
        await Recusa(PostgresErrorCodes.CheckViolation, Estornar("  "), "ck_recebimento_motivo_estorno");
        await Recusa(PostgresErrorCodes.CheckViolation,
            c.Database.ExecuteSqlAsync($"UPDATE recebimento SET estornado_em = now(), motivo_estorno = 'engano'"), "ck_recebimento_estorno");
        Assert.Equal(1, await Estornar("engano"));
        await Recusa(Recusado, Estornar("de novo"));
    }

    // CA102
    [Fact]
    public async Task parcelas_no_pix_recusadas()
    {
        var (c, b, _) = await ComRecebimentoAsync();
        await using var __ = c;
        Task<int> Novo(decimal valor, string forma, short parcelas, string chave) => c.Database.ExecuteSqlAsync(
            $"INSERT INTO recebimento (conta_id, valor, forma, parcelas, recebido_em, chave_idempotencia) VALUES ({b.Conta}, {valor}, {forma}::forma_recebimento, {parcelas}, {Hoje}, {chave})");

        await Recusa(PostgresErrorCodes.CheckViolation, Novo(10m, "pix", 2, "k2"), "ck_recebimento_parcelamento");
        await Recusa(PostgresErrorCodes.CheckViolation, Novo(10m, "cartao_credito", 25, "k3"), "ck_recebimento_parcelas");
        await Recusa(PostgresErrorCodes.CheckViolation, Novo(0m, "pix", 1, "k4"), "ck_recebimento_valor");
        await Recusa(PostgresErrorCodes.UniqueViolation, Novo(10m, "pix", 1, "k1"), "recebimento_chave_unica");
        await Recusa(PostgresErrorCodes.CheckViolation,
            c.Database.ExecuteSqlAsync($"UPDATE forma_pagamento SET maximo_parcelas = 2 WHERE forma = 'pix'"), "ck_forma_pagamento_parcelamento");
        Assert.Equal(1, await Novo(10m, "cartao_credito", 3, "k5"));
    }

    // RN15 e RN69: vale o líquido do pedido, sem os estornados e menos as devoluções.
    [Fact]
    public void Saldo_soma_o_pedido_sem_estornados_e_menos_devolucoes()
    {
        Recebimento Recebido(decimal valor) => new(Guid.NewGuid(), valor, FormaRecebimento.Pix, 1, Hoje, "k", null, Agora);
        var devolucao = new Devolucao(Guid.NewGuid(), 10m, FormaRecebimento.Pix, Hoje, CausaDevolucao.Excedente, 0m, "a mais", "d", null, Agora);

        var parcial = Saldo.De(100m, 40m, [Recebido(30m), Recebido(10m)], []);
        var excedente = Saldo.De(100m, 40m, [Recebido(120m)], [devolucao]);
        var descoberto = Saldo.De(100m, 40m, [Recebido(45m)], [devolucao]);

        Assert.Equal((true, false, 60m, 0m), (parcial.SinalCoberto, parcial.SaldoPago, parcial.APagar, parcial.Excedente));
        Assert.Equal((true, true, 0m, 10m), (excedente.SinalCoberto, excedente.SaldoPago, excedente.APagar, excedente.Excedente));
        Assert.Equal((false, 65m), (descoberto.SinalCoberto, descoberto.APagar));
    }
}
