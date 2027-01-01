using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Producao.Entrega;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Fila de produção (CA131).</summary>
[Collection(BancoColecao.Nome)]
public sealed class ProducaoTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Fila = "/api/v1/producao";
    // 2h UTC do dia 31 ainda é dia 30 em São Paulo.
    private static readonly DateTimeOffset Agora = new(2026, 12, 31, 2, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Hoje = new(2026, 12, 30);

    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync(), new RelogioFixo());
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private sealed class RelogioFixo : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private Task<Guid> PedidoAsync(StatusPedido status, DateOnly? entrega, short prioridade = 0) => _api.NoBancoAsync(async b =>
    {
        var cliente = new Cliente("Ana Souza", $"{Guid.NewGuid():N}@exemplo.com", null, null, null, null, Agora);
        var pedido = new Pedido(cliente.Id, CanalPedido.Balcao, null, Agora);
        b.AddRange(cliente, pedido);
        b.Entry(pedido).Property(p => p.Status).CurrentValue = status;
        b.Entry(pedido).Property(p => p.EntregaPrevista).CurrentValue = entrega;
        b.Entry(pedido).Property(p => p.Prioridade).CurrentValue = prioridade;
        await b.SaveChangesAsync();
        return pedido.Id;
    });

    private async Task<ListaPaginada<PedidoNaFilaResposta>> FilaAsync(string filtro = "") =>
        (await _papeleiro.GetFromJsonAsync<ListaPaginada<PedidoNaFilaResposta>>($"{Fila}?{filtro}"))!;

    private static Task<HttpResponseMessage> PriorizarAsync(HttpClient quem, Guid pedido, int? prioridade, int? versao) =>
        quem.PatchAsJsonAsync($"/api/v1/pedidos/{pedido}/prioridade", new PrioridadeEntrada(prioridade, versao));

    [Fact]
    public async Task ordem()
    {
        var depois = await PedidoAsync(StatusPedido.SinalPago, Hoje.AddDays(5));
        var antes = await PedidoAsync(StatusPedido.EmProducao, Hoje.AddDays(1));
        var urgente = await PedidoAsync(StatusPedido.Pronto, Hoje.AddDays(9), prioridade: 2);

        var fila = await FilaAsync();
        Assert.Equal([urgente, antes, depois], fila.Itens.Select(p => p.Id));
        Assert.Equal(("pronto", 2, "Ana Souza", Hoje.AddDays(9)),
            (fila.Itens[0].Situacao, fila.Itens[0].Prioridade, fila.Itens[0].Cliente, fila.Itens[0].EntregaPrevista));
        var segunda = await FilaAsync("tamanho=2&pagina=2");
        Assert.Equal((3, depois), (segunda.Total, Assert.Single(segunda.Itens).Id));
        Assert.Equal(antes, Assert.Single((await FilaAsync("status=em_producao")).Itens).Id);

        var mudado = await CenarioDePedido.LerAsync<PedidoNaFilaResposta>(
            await PriorizarAsync(_papeleiro, depois, 9, fila.Itens[2].Versao), HttpStatusCode.OK);
        Assert.Equal((9, fila.Itens[2].Versao + 1), (mudado.Prioridade, mudado.Versao));
        Assert.Equal([depois, urgente, antes], (await FilaAsync()).Itens.Select(p => p.Id));
    }

    [Fact]
    public async Task sem_aguardando_sinal()
    {
        foreach (var status in Enum.GetValues<StatusPedido>()) await PedidoAsync(status, Hoje);

        Assert.Equal(["em_producao", "pronto", "sinal_pago"], (await FilaAsync()).Itens.Select(p => p.Situacao).Order());
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _papeleiro.GetAsync($"{Fila}?status=aguardando_sinal")).StatusCode);
    }

    [Fact]
    public async Task atrasado_no_fuso()
    {
        var ontem = await PedidoAsync(StatusPedido.EmProducao, Hoje.AddDays(-1));
        var hoje = await PedidoAsync(StatusPedido.SinalPago, Hoje);

        var fila = await FilaAsync();
        Assert.Equal([(ontem, true), (hoje, false)], fila.Itens.Select(p => (p.Id, p.Atrasado)));
    }

    [Fact]
    public async Task prioridade_409()
    {
        var pedido = await PedidoAsync(StatusPedido.SinalPago, Hoje);
        var fora = await PedidoAsync(StatusPedido.AguardandoSinal, Hoje);

        Assert.Equal(HttpStatusCode.OK, (await PriorizarAsync(_papeleiro, pedido, 1, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PriorizarAsync(_papeleiro, pedido, 2, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PriorizarAsync(_papeleiro, fora, 2, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PriorizarAsync(_papeleiro, Guid.NewGuid(), 2, 1)).StatusCode);
        foreach (var (prioridade, versao) in new (int?, int?)[] { (-1, 2), (10, 2), (null, 2), (2, null) })
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await PriorizarAsync(_papeleiro, pedido, prioridade, versao)).StatusCode);
        Assert.Equal(1, Assert.Single((await FilaAsync()).Itens).Prioridade);
    }

    [Theory]
    [InlineData("estoque")]
    [InlineData("cliente")]
    public async Task estoque_403(string papel)
    {
        var pedido = await PedidoAsync(StatusPedido.SinalPago, Hoje);
        var outro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Eva", "eva@exemplo.com", papel));

        Assert.Equal(HttpStatusCode.Forbidden, (await outro.GetAsync(Fila)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PriorizarAsync(outro, pedido, 5, 1)).StatusCode);
    }

    [Fact]
    public async Task sem_entrega_prevista_por_ultimo()
    {
        var sem = await PedidoAsync(StatusPedido.SinalPago, null);
        var com = await PedidoAsync(StatusPedido.SinalPago, Hoje.AddDays(30));

        var fila = await FilaAsync();
        Assert.Equal([(com, false), (sem, false)], fila.Itens.Select(p => (p.Id, p.Atrasado)));
    }

    [Fact]
    public async Task paginacao_fora_do_limite_e_ajustada()
    {
        await PedidoAsync(StatusPedido.SinalPago, Hoje);

        var fila = await FilaAsync("pagina=-1&tamanho=1000");
        Assert.Equal((1, 100, 1), (fila.Pagina, fila.Tamanho, fila.Itens.Count));
        Assert.Empty((await FilaAsync($"pagina={int.MaxValue}")).Itens);
        Assert.Equal(HttpStatusCode.BadRequest, (await _papeleiro.GetAsync($"{Fila}?pagina=abc")).StatusCode);
    }

    private static Task<HttpResponseMessage> RemarcarAsync(HttpClient quem, Guid pedido, DateOnly? data, int? versao) =>
        quem.PatchAsJsonAsync($"/api/v1/pedidos/{pedido}/entrega-prevista", new EntregaPrevistaEntrada(data, versao));

    [Theory]
    [InlineData(StatusPedido.SinalPago)]
    [InlineData(StatusPedido.EmProducao)]
    [InlineData(StatusPedido.Pronto)]
    public async Task remarca_entrega_e_saldo(StatusPedido situacao)
    {
        var id = await PedidoAsync(situacao, Hoje.AddDays(5));
        await _api.NoBancoAsync(async b =>
        {
            b.Add(new ContaReceber(id, TipoCobranca.Saldo, 40m, Hoje.AddDays(5), null, Agora));
            return await b.SaveChangesAsync();
        });

        // Hoje, no fuso da papelaria, ainda vale.
        var remarcado = await CenarioDePedido.LerAsync<PedidoNaFilaResposta>(await RemarcarAsync(_papeleiro, id, Hoje, 1), HttpStatusCode.OK);

        Assert.Equal((Hoje, false, 2), (remarcado.EntregaPrevista, remarcado.Atrasado, remarcado.Versao));
        var saldo = await _api.NoBancoAsync(b => b.ContasReceber.AsNoTracking().SingleAsync(c => c.PedidoId == id));
        Assert.Equal((40m, (DateOnly?)Hoje), (saldo.Valor, saldo.Vencimento));
    }

    [Fact]
    public async Task remarcar_recusa()
    {
        var pedido = await PedidoAsync(StatusPedido.SinalPago, Hoje.AddDays(5));

        foreach (var (data, versao) in new (DateOnly?, int?)[] { (Hoje.AddDays(-1), 1), (null, 1), (Hoje.AddDays(4000), 1), (Hoje, null) })
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await RemarcarAsync(_papeleiro, pedido, data, versao)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await RemarcarAsync(_papeleiro, pedido, Hoje, 9)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await RemarcarAsync(_papeleiro, Guid.NewGuid(), Hoje, 1)).StatusCode);
        foreach (var situacao in Enum.GetValues<StatusPedido>().Except(Pedido.NaFila))
            Assert.Equal(HttpStatusCode.Conflict, (await RemarcarAsync(_papeleiro, await PedidoAsync(situacao, Hoje), Hoje.AddDays(1), 1)).StatusCode);
        Assert.Equal(Hoje.AddDays(5), Assert.Single((await FilaAsync()).Itens).EntregaPrevista);
    }

    [Theory]
    [InlineData("estoque")]
    [InlineData("financeiro")]
    [InlineData("cliente")]
    public async Task remarcar_403(string papel)
    {
        var pedido = await PedidoAsync(StatusPedido.SinalPago, Hoje);
        var outro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Eva", "eva@exemplo.com", papel));

        Assert.Equal(HttpStatusCode.Forbidden, (await RemarcarAsync(outro, pedido, Hoje.AddDays(1), 1)).StatusCode);
    }

    [Fact]
    public async Task migracao_aplica_reverte()
    {
        var opcoes = new DbContextOptionsBuilder<MaunzDbContext>()
            .UseNpgsql(await banco.CriarBancoVazioAsync(), MaunzDbContext.MapearEnums).Options;
        await using var contexto = new MaunzDbContext(opcoes);
        var migrador = contexto.GetService<IMigrator>();
        var (insumo, cliente) = (Guid.NewGuid(), Guid.NewGuid());
        Task<int> Novos() => contexto.Database.SqlQuery<int>($"""
            SELECT ((SELECT count(*) FROM information_schema.columns WHERE (table_name, column_name) IN (('movimento_estoque', 'item_id'), ('pedido', 'prioridade')))
                + (SELECT count(*) FROM pg_indexes WHERE indexname IN ('movimento_estoque_baixa_unica', 'pedido_fila')))::int AS "Value"
            """).SingleAsync();

        // Já há pedido e movimento quando a migração da produção chega.
        var anterior = contexto.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_Producao")).Last();
        await migrador.MigrateAsync(anterior);
        await contexto.Database.ExecuteSqlAsync($"INSERT INTO insumo (id, nome, unidade) VALUES ({insumo}, 'Fita', 'm')");
        await contexto.Database.ExecuteSqlAsync($"INSERT INTO movimento_estoque (insumo_id, tipo, quantidade, custo_unitario) VALUES ({insumo}, 'entrada_compra', 5, 1)");
        await contexto.Database.ExecuteSqlAsync($"INSERT INTO cliente (id, nome, email) VALUES ({cliente}, 'Ana', 'ana@exemplo.com')");
        await contexto.Database.ExecuteSqlAsync($"INSERT INTO pedido (cliente_id) VALUES ({cliente})");

        await migrador.MigrateAsync();
        Assert.Equal(4, await Novos());
        var erro = await Assert.ThrowsAsync<PostgresException>(() => contexto.Database.ExecuteSqlAsync(
            $"INSERT INTO movimento_estoque (insumo_id, tipo, quantidade, custo_unitario) VALUES ({insumo}, 'saida_producao', -1, 1)"));
        Assert.Equal("ck_movimento_estoque_item", erro.ConstraintName);

        await migrador.MigrateAsync(anterior);
        Assert.Equal(0, await Novos());
        await migrador.MigrateAsync();
        Assert.Equal(4, await Novos());
    }
}
