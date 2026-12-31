using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Estoque.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Saldo, extrato e estoque baixo (CA125, CA126), saídas e estorno (CA127, CA128) e a migração do estoque.</summary>
[Collection(BancoColecao.Nome)]
public sealed partial class EstoqueTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Estoque = "/api/v1/estoque";
    private static readonly DateTimeOffset Dia = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

    private ApiFactory _api = null!;
    private HttpClient _estoque = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _estoque = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Eva", "eva@exemplo.com", "estoque"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private Task<Guid> InsumoAsync(string nome, decimal minimo = 0m, params (TipoMovimento Tipo, decimal Quantidade)[] movimentos) =>
        _api.NoBancoAsync(async b =>
        {
            var insumo = new Insumo(nome, UnidadeMedida.M, 0.5m, minimo, null, Dia);
            b.Add(insumo);
            await b.SaveChangesAsync();
            // Um por dia, na ordem dada.
            b.AddRange(movimentos.Select((m, n) => new MovimentoEstoque(insumo.Id, m.Tipo, m.Quantidade, 0.5m, null, null,
                m.Tipo is TipoMovimento.SaidaManual or TipoMovimento.Perda or TipoMovimento.Ajuste ? "Contagem" : null, null, Dia.AddDays(n))));
            await b.SaveChangesAsync();
            return insumo.Id;
        });

    private async Task<ListaPaginada<SaldoResposta>> SaldosAsync(string filtro = "") =>
        (await _estoque.GetFromJsonAsync<ListaPaginada<SaldoResposta>>($"{Estoque}?{filtro}"))!;

    private async Task<ListaPaginada<MovimentoResposta>> ExtratoAsync(Guid insumo, string filtro = "") =>
        (await _estoque.GetFromJsonAsync<ListaPaginada<MovimentoResposta>>($"{Estoque}/{insumo}/movimentos?{filtro}"))!;

    [Fact]
    public async Task saldo_soma()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 10.125m), (TipoMovimento.SaidaManual, -2.5m),
            (TipoMovimento.Sobra, 0.001m), (TipoMovimento.Perda, -0.25m));
        await InsumoAsync("Cola", 0m, (TipoMovimento.EntradaCompra, 3m));

        var saldo = Assert.Single((await SaldosAsync("q=fit")).Itens);

        Assert.Equal((fita, "m", 7.376m, false, false), (saldo.InsumoId, saldo.Unidade, saldo.Saldo, saldo.Baixo, saldo.Excluido));
    }

    [Fact]
    public async Task sem_movimento_zero()
    {
        var fita = await InsumoAsync("Fita");

        var saldo = Assert.Single((await SaldosAsync()).Itens);

        Assert.Equal((fita, 0m, false), (saldo.InsumoId, saldo.Saldo, saldo.Baixo));
        Assert.Empty((await ExtratoAsync(fita)).Itens);
    }

    [Fact]
    public async Task extrato_paginado()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 10m), (TipoMovimento.SaidaManual, -1m), (TipoMovimento.Perda, -2m));

        var segunda = await ExtratoAsync(fita, "tamanho=2&pagina=2");
        Assert.Equal((3, 2, 10m), (segunda.Total, segunda.Pagina, Assert.Single(segunda.Itens).Quantidade));
        Assert.Equal(["perda", "saida_manual", "entrada_compra"], (await ExtratoAsync(fita)).Itens.Select(m => m.Tipo));
        Assert.Equal(-1m, Assert.Single((await ExtratoAsync(fita, "tipo=saida_manual")).Itens).Quantidade);
        Assert.Equal(-1m, Assert.Single((await ExtratoAsync(fita, "de=2026-12-21&ate=2026-12-21")).Itens).Quantidade);
        foreach (var invalido in new[] { "tipo=nada", "tipo=1", "de=ontem", "ate=x", "de=2026-12-22&ate=2026-12-21" })
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _estoque.GetAsync($"{Estoque}/{fita}/movimentos?{invalido}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _estoque.GetAsync($"{Estoque}/{Guid.NewGuid()}/movimentos")).StatusCode);
    }

    [Fact]
    public async Task filtro_baixo()
    {
        var abaixo = await InsumoAsync("Abaixo", 5m, (TipoMovimento.EntradaCompra, 4.999m));
        var igual = await InsumoAsync("Igual", 5m, (TipoMovimento.EntradaCompra, 5m));
        var vazio = await InsumoAsync("Vazio", 1m);

        var baixos = await SaldosAsync("baixo=true&tamanho=1&pagina=2");

        Assert.Equal((2, vazio), (baixos.Total, Assert.Single(baixos.Itens).InsumoId));
        Assert.Equal(abaixo, (await SaldosAsync("baixo=true")).Itens[0].InsumoId);
        Assert.Equal(igual, Assert.Single((await SaldosAsync("baixo=false")).Itens).InsumoId);
    }

    [Fact]
    public async Task cliente_403()
    {
        var fita = await InsumoAsync("Fita");
        var cliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Ana", "ana@exemplo.com", "cliente"));

        foreach (var url in new[] { Estoque, $"{Estoque}/{fita}/movimentos" })
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task excluido_no_extrato()
    {
        var comSaldo = await InsumoAsync("Fita", 9m, (TipoMovimento.EntradaCompra, 2m));
        var zerado = await InsumoAsync("Cola", 9m, (TipoMovimento.EntradaCompra, 2m), (TipoMovimento.SaidaManual, -2m));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE insumo SET excluido_em = now()"));

        var saldo = Assert.Single((await SaldosAsync()).Itens);

        Assert.Equal((comSaldo, "Fita", 2m, false, true), (saldo.InsumoId, saldo.Nome, saldo.Saldo, saldo.Baixo, saldo.Excluido));
        Assert.Empty((await SaldosAsync("baixo=true")).Itens);
        Assert.Equal(2m, Assert.Single((await ExtratoAsync(comSaldo)).Itens).Quantidade);
        Assert.Equal(2, (await ExtratoAsync(zerado)).Total);
    }

    [Fact]
    public async Task migracao_aplica_reverte_com_entradas()
    {
        var opcoes = new DbContextOptionsBuilder<MaunzDbContext>()
            .UseNpgsql(await banco.CriarBancoVazioAsync(), MaunzDbContext.MapearEnums).Options;
        await using var contexto = new MaunzDbContext(opcoes);
        var migrador = contexto.GetService<IMigrator>();
        var insumo = Guid.NewGuid();
        Task<int> Novos() => contexto.Database.SqlQuery<int>($"""
            SELECT ((SELECT count(*) FROM information_schema.tables WHERE table_name IN ('inventario', 'inventario_item'))
                + (SELECT count(*) FROM information_schema.columns WHERE table_name = 'movimento_estoque' AND column_name IN ('estorna_id', 'inventario_id', 'chave_idempotencia'))
                + (SELECT count(*) FROM pg_enum e JOIN pg_type t ON t.oid = e.enumtypid WHERE t.typname = 'tipo_movimento'))::int AS "Value"
            """).SingleAsync();
        Task<int> IncluirAsync(string tipo, decimal quantidade, string? observacao = null) => contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO movimento_estoque (insumo_id, tipo, quantidade, custo_unitario, observacao) VALUES ({insumo}, {tipo}::tipo_movimento, {quantidade}, 1, {observacao})");

        // O banco já tem entrada de compra quando a migração do estoque chega.
        await migrador.MigrateAsync("Compras");
        await contexto.Database.ExecuteSqlAsync($"INSERT INTO insumo (id, nome, unidade) VALUES ({insumo}, 'Fita', 'm')");
        await IncluirAsync("entrada_compra", 5m);
        await contexto.MigrarAsync();
        Assert.Equal(12, await Novos());
        await migrador.MigrateAsync("Compras");
        Assert.Equal(1, await Novos());
        await contexto.MigrarAsync();
        Assert.Equal(12, await Novos());

        foreach (var (tipo, quantidade, observacao) in new[]
        {
            ("entrada_compra", -1m, "x"), ("sobra", -1m, "x"), ("saida_manual", 1m, "x"), ("perda", 1m, "x"), ("saida_producao", 1m, "x"),
            ("perda", -1m, null), ("saida_manual", -1m, null), ("ajuste", 1m, " "), ("estorno", -1m, null), ("estorno", -1m, "Sem origem"),
        })
        {
            var erro = await Assert.ThrowsAsync<PostgresException>(() => IncluirAsync(tipo, quantidade, observacao));
            Assert.Equal(PostgresErrorCodes.CheckViolation, erro.SqlState);
        }
        await IncluirAsync("sobra", 1m);
        await IncluirAsync("saida_manual", -1m, "Uso");
        await IncluirAsync("perda", -1m, "Molhou");
        await IncluirAsync("ajuste", 1m, "Contagem");
        await IncluirAsync("saida_producao", -1m);

        // Estorno só com origem, uma vez por movimento; a chave não se repete.
        var entrada = await contexto.Database.SqlQuery<Guid>($"SELECT id AS \"Value\" FROM movimento_estoque WHERE tipo::text = 'entrada_compra'").SingleAsync();
        Task<int> EstornarAsync() => contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO movimento_estoque (insumo_id, tipo, quantidade, custo_unitario, observacao, estorna_id) VALUES ({insumo}, 'estorno', -1, 1, 'x', {entrada})");
        Task<int> ComChaveAsync() => contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO movimento_estoque (insumo_id, tipo, quantidade, custo_unitario, chave_idempotencia) VALUES ({insumo}, 'sobra', 1, 1, 'k')");
        foreach (var (incluir, indice) in new (Func<Task<int>>, string)[]
            { (EstornarAsync, "movimento_estoque_estorno_unico"), (ComChaveAsync, "movimento_estoque_chave_unica") })
        {
            await incluir();
            var erro = await Assert.ThrowsAsync<PostgresException>(incluir);
            Assert.Equal((PostgresErrorCodes.UniqueViolation, indice), (erro.SqlState, erro.ConstraintName));
        }
        var origemIndevida = await Assert.ThrowsAsync<PostgresException>(() => contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO movimento_estoque (insumo_id, tipo, quantidade, custo_unitario, estorna_id) VALUES ({insumo}, 'sobra', 1, 1, {entrada})"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, origemIndevida.SqlState);

        // Com movimento de tipo novo a volta falha, e nada se perde.
        Task<int> Linhas() => contexto.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM movimento_estoque").SingleAsync();
        var antes = await Linhas();
        await Assert.ThrowsAsync<PostgresException>(() => migrador.MigrateAsync("Compras"));
        Assert.Equal((antes, 12), (await Linhas(), await Novos()));
    }
}
