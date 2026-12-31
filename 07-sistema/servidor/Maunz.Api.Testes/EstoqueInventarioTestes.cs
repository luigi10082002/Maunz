using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Compras.Entrega;
using Maunz.Api.Modulos.Estoque.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Inventário (CA129).</summary>
public sealed partial class EstoqueTestes
{
    private const string Inventarios = $"{Estoque}/inventarios";
    private static readonly DateTimeOffset Contagem = new(2026, 12, 30, 18, 0, 0, TimeSpan.FromHours(-3));

    private Task<HttpResponseMessage> EnviarInventarioAsync(InventarioEntrada corpo, string? chave = null)
    {
        var envio = new HttpRequestMessage(HttpMethod.Post, Inventarios) { Content = JsonContent.Create(corpo) };
        envio.Headers.Add("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        return _estoque.SendAsync(envio);
    }

    private static InventarioEntrada Contado(params (Guid Insumo, decimal Contado, decimal Visto)[] itens) =>
        new(Contagem, [.. itens.Select(i => new InventarioItemEntrada(i.Insumo, i.Contado, i.Visto))]);

    private static Task<InventarioResposta> InventarioCriadoAsync(HttpResponseMessage resposta) =>
        CenarioDePedido.LerAsync<InventarioResposta>(resposta, HttpStatusCode.Created);

    private Task<int> AjustesAsync() => _api.NoBancoAsync(b => b.MovimentosEstoque.CountAsync(m => m.Tipo == TipoMovimento.Ajuste));

    [Fact]
    public async Task ajusta_diferencas()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 10m));
        var cola = await InsumoAsync("Cola", 0m, (TipoMovimento.EntradaCompra, 2m));
        var novo = await InsumoAsync("Papel");

        var criado = await InventarioCriadoAsync(await EnviarInventarioAsync(Contado((fita, 7.5m, 10m), (cola, 3m, 2m), (novo, 40m, 0m))));

        Assert.Equal(("Eva", Contagem), (criado.CriadoPor, criado.ContadoEm));
        Assert.Equal([("Cola", 2m, 3m, 1m), ("Fita", 10m, 7.5m, -2.5m), ("Papel", 0m, 40m, 40m)],
            criado.Itens.Select(i => (i.Nome, i.SaldoSistema, i.Contado, i.Diferenca)));
        foreach (var (insumo, saldo) in new[] { (fita, 7.5m), (cola, 3m), (novo, 40m) })
            Assert.Equal(saldo, await SaldoDoBancoAsync(insumo));
        var ajuste = (await ExtratoAsync(fita, "tipo=ajuste")).Itens.Single();
        Assert.Equal((-2.5m, "Inventário", criado.Id, 0.5m), (ajuste.Quantidade, ajuste.Observacao, ajuste.InventarioId, ajuste.CustoUnitario));

        var lido = await _estoque.GetFromJsonAsync<InventarioResposta>($"{Inventarios}/{criado.Id}");
        Assert.Equal(criado.Itens, lido!.Itens);
        Assert.Equal(HttpStatusCode.NotFound, (await _estoque.GetAsync($"{Inventarios}/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task sem_diferenca_sem_movimento()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 10m));

        var criado = await InventarioCriadoAsync(await EnviarInventarioAsync(Contado((fita, 10m, 10m))));

        Assert.Equal(0m, Assert.Single(criado.Itens).Diferenca);
        Assert.Equal(0, await AjustesAsync());
    }

    [Fact]
    public async Task saldo_mudou_409()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 10m));
        var cola = await InsumoAsync("Cola", 0m, (TipoMovimento.EntradaCompra, 2m));
        await CriadoAsync(await LancarAsync(fita, "saida_manual", 1m));

        var resposta = await EnviarInventarioAsync(Contado((fita, 8m, 10m), (cola, 1m, 2m)));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        var item = Assert.Single((await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("itens").EnumerateArray());
        Assert.Equal((fita, 10m, 9m), (item.GetProperty("insumoId").GetGuid(), item.GetProperty("saldoVisto").GetDecimal(),
            item.GetProperty("saldoAtual").GetDecimal()));
        Assert.Equal(0, await AjustesAsync());
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM inventario").SingleAsync()));
    }

    [Fact]
    public async Task contado_negativo_422()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 10m));

        await CampoAsync(await EnviarInventarioAsync(Contado((fita, -0.001m, 10m))), "itens[0].contado");
        await CampoAsync(await EnviarInventarioAsync(Contado((fita, 1.0001m, 10m))), "itens[0].contado");
        await CampoAsync(await EnviarInventarioAsync(Contado((fita, 1m, 10m), (fita, 1m, 10m))), "itens[1].insumoId");
        await CampoAsync(await EnviarInventarioAsync(Contado((fita, 1m, 10m), (Guid.NewGuid(), 1m, 0m))), "itens[1].insumoId");
        await CampoAsync(await EnviarInventarioAsync(Contado()), "itens");
        await CampoAsync(await EnviarInventarioAsync(Contado((fita, 1m, 10m)) with { ContadoEm = DateTimeOffset.UtcNow.AddYears(5) }), "contadoEm");
        await CampoAsync(await EnviarInventarioAsync(Contado((fita, 1m, 10m)), new string('k', 65)), "chaveIdempotencia");
        Assert.Equal(10m, await SaldoDoBancoAsync(fita));
    }

    [Fact]
    public async Task inventario_idempotente()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 10m));
        var envio = Contado((fita, 8m, 10m));

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => EnviarInventarioAsync(envio, "inv1")));
        var ids = new List<Guid>();
        foreach (var resposta in respostas) ids.Add((await InventarioCriadoAsync(resposta)).Id);

        Assert.Single(ids.Distinct());
        Assert.Equal(1, await AjustesAsync());
        Assert.Equal(8m, await SaldoDoBancoAsync(fita));
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarInventarioAsync(Contado((fita, 7m, 10m)), "inv1")).StatusCode);
        await CampoAsync(await EnviarInventarioAsync(Contado((fita, 8m, 10m), (fita, 8m, 10m)), "inv1"), "itens[1].insumoId");
    }

    [Fact]
    public async Task inventario_com_saida_simultanea()
    {
        for (var vez = 0; vez < 5; vez++)
        {
            var fita = await InsumoAsync($"Fita {vez}", 0m, (TipoMovimento.EntradaCompra, 10m));

            var inventario = EnviarInventarioAsync(Contado((fita, 8m, 10m)));
            var saida = LancarAsync(fita, "saida_manual", 1m);
            await Task.WhenAll(inventario, saida);

            await CriadoAsync(await saida);
            // Ou a contagem entrou antes (8 - 1), ou a saída antes e a contagem é recusada (10 - 1).
            var status = (await inventario).StatusCode;
            Assert.Contains(status, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
            Assert.Equal(status == HttpStatusCode.Created ? 7m : 9m, await SaldoDoBancoAsync(fita));
        }
    }

    [Fact]
    public async Task inventario_chave_unica_e_contado_no_banco()
    {
        var fita = await InsumoAsync("Fita");
        await InventarioCriadoAsync(await EnviarInventarioAsync(Contado((fita, 1m, 0m)), "inv1"));

        var repetida = await Assert.ThrowsAsync<PostgresException>(() => _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(
            $"INSERT INTO inventario (id, chave) VALUES (gen_random_uuid(), 'inv1')")));
        Assert.Equal("inventario_chave_unica", repetida.ConstraintName);
        var negativo = await Assert.ThrowsAsync<PostgresException>(() => _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(
            $"UPDATE inventario_item SET contado = -1")));
        Assert.Equal("ck_inventario_item_contado", negativo.ConstraintName);
    }

    [Fact]
    public async Task reflete_na_lista_de_compras()
    {
        var fita = await InsumoAsync("Fita", 5m, (TipoMovimento.EntradaCompra, 10m));
        async Task<NecessidadeResposta[]> ListaAsync()
        {
            var lista = (await _estoque.GetFromJsonAsync<NecessidadesResposta>("/api/v1/compras/necessidades?incluirMinimo=true"))!;
            return [.. lista.Fornecedores.SelectMany(f => f.Insumos).Concat(lista.SemFornecedor).Where(x => x.InsumoId == fita)];
        }
        // Acima do mínimo, não há o que comprar.
        Assert.Empty(await ListaAsync());

        await InventarioCriadoAsync(await EnviarInventarioAsync(Contado((fita, 2m, 10m))));

        var linha = Assert.Single(await ListaAsync());
        Assert.Equal((2m, 3m), (linha.Saldo, linha.Necessidade));
    }
}
