using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Pagar.Entrega;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Contas a pagar e despesas (CA136), pagamento e estorno (CA138) e a migração ContasPagar. As contas das compras ficam em ComprasTestes (CA137).</summary>
public sealed class PagarTestes(BancoFixture banco) : IAsyncLifetime, IClassFixture<BancoFixture>
{
    private const string Contas = "/api/v1/contas-pagar";
    private const string Categorias = "/api/v1/categorias-despesa";
    private static readonly DateOnly Vence = new(2027, 1, 31);
    private static readonly DateOnly Pago = new(2026, 1, 15);

    private ApiFactory _api = null!;
    private HttpClient _financeiro = null!;

    private sealed class Relogio : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);
    }

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync(), new Relogio());
        _financeiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Fia", "fia@exemplo.com", "financeiro"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private static ContaPagarEntrada Despesa(decimal valor = 100m, int? parcelas = null) =>
        new(CategoriaDespesa.DeCompras, "Aluguel", valor, Vence, Parcelas: parcelas);

    private static async Task<T> LerAsync<T>(HttpResponseMessage resposta, HttpStatusCode status = HttpStatusCode.OK)
    {
        Assert.True(resposta.StatusCode == status, $"{(int)resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        return (await resposta.Content.ReadFromJsonAsync<T>())!;
    }

    private static async Task RecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string? campo = null)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.StatusCode == status, $"{(int)resposta.StatusCode}: {texto}");
        if (campo is null) return;
        using var corpo = JsonDocument.Parse(texto);
        Assert.True(corpo.RootElement.GetProperty("errors").TryGetProperty(campo, out _), texto);
    }

    private async Task<List<ContaPagarResposta>> LancarAsync(ContaPagarEntrada entrada) =>
        await LerAsync<List<ContaPagarResposta>>(await _financeiro.PostAsJsonAsync(Contas, entrada), HttpStatusCode.Created);

    private Task<ListaPaginada<ContaPagarResposta>> ListarAsync(string filtro = "") =>
        _financeiro.GetFromJsonAsync<ListaPaginada<ContaPagarResposta>>($"{Contas}{filtro}")!;

    [Fact]
    public async Task despesa_201()
    {
        var conta = Assert.Single(await LancarAsync(Despesa()));
        Assert.Equal(("Aluguel", 100m, Vence, "aberta", (short)1, "Compras"),
            (conta.Descricao, conta.Valor, conta.Vencimento, conta.Situacao, conta.TotalParcelas, conta.Categoria));
        Assert.Equal(conta.Id, Assert.Single((await ListarAsync("?situacao=aberta&de=2027-01-31&ate=2027-01-31")).Itens).Id);
        Assert.Empty((await ListarAsync("?situacao=paga")).Itens);
        await RecusaAsync(await _financeiro.GetAsync($"{Contas}?situacao=x"), HttpStatusCode.UnprocessableEntity, "situacao");

        var nova = await LerAsync<ContaPagarResposta>(await _financeiro.PatchAsJsonAsync($"{Contas}/{conta.Id}",
            Despesa(80m) with { Versao = conta.Versao }));
        Assert.Equal((80m, 2), (nova.Valor, nova.Versao));
        await RecusaAsync(await _financeiro.PatchAsJsonAsync($"{Contas}/{conta.Id}", Despesa() with { Versao = 1 }), HttpStatusCode.Conflict);
        await RecusaAsync(await _financeiro.PatchAsJsonAsync($"{Contas}/{Guid.NewGuid()}", Despesa() with { Versao = 1 }), HttpStatusCode.NotFound);

        await RecusaAsync(await _financeiro.PostAsJsonAsync($"{Contas}/{conta.Id}/cancelamento", new ContaPagarCancelamentoEntrada(1)),
            HttpStatusCode.Conflict);
        for (var vez = 0; vez < 2; vez++)
            Assert.Equal("cancelada", (await LerAsync<ContaPagarResposta>(await _financeiro.PostAsJsonAsync($"{Contas}/{conta.Id}/cancelamento",
                new ContaPagarCancelamentoEntrada(nova.Versao)))).Situacao);
        await RecusaAsync(await _financeiro.PostAsJsonAsync($"{Contas}/{Guid.NewGuid()}/cancelamento", new ContaPagarCancelamentoEntrada(1)),
            HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task parcelas_somam_o_total()
    {
        var contas = await LancarAsync(Despesa(100m, 3));
        Assert.Equal([33.33m, 33.33m, 33.34m], contas.Select(c => c.Valor));
        Assert.Equal([Vence, new(2027, 2, 28), new(2027, 3, 31)], contas.Select(c => c.Vencimento));
        Assert.Equal([1, 2, 3], contas.Select(c => (int)c.Parcela));
        await RecusaAsync(await _financeiro.PostAsJsonAsync(Contas, Despesa(0.02m, 3)), HttpStatusCode.UnprocessableEntity, "parcelas");
        await RecusaAsync(await _financeiro.PostAsJsonAsync(Contas, Despesa(100m, 49)), HttpStatusCode.UnprocessableEntity, "parcelas");
    }

    [Fact]
    public async Task vencimento_obrigatorio_422()
    {
        await RecusaAsync(await _financeiro.PostAsJsonAsync(Contas, Despesa() with { Vencimento = null }), HttpStatusCode.UnprocessableEntity, "vencimento");
        await RecusaAsync(await _financeiro.PostAsJsonAsync(Contas, Despesa() with { CategoriaId = Guid.NewGuid() }),
            HttpStatusCode.UnprocessableEntity, "categoriaId");
        await RecusaAsync(await _financeiro.PostAsJsonAsync(Contas, Despesa() with { FornecedorId = Guid.NewGuid() }),
            HttpStatusCode.UnprocessableEntity, "fornecedorId");
        await RecusaAsync(await _financeiro.PostAsJsonAsync(Contas, Despesa(1.001m)), HttpStatusCode.UnprocessableEntity, "valor");
    }

    [Fact]
    public async Task cancelar_paga_409()
    {
        var conta = Assert.Single(await LancarAsync(Despesa()));
        await RegistrarAsync(conta.Id, Pagamento(40m));

        await RecusaAsync(await _financeiro.PostAsJsonAsync($"{Contas}/{conta.Id}/cancelamento", new ContaPagarCancelamentoEntrada(conta.Versao)),
            HttpStatusCode.Conflict);
        await RecusaAsync(await _financeiro.PatchAsJsonAsync($"{Contas}/{conta.Id}", Despesa() with { Versao = conta.Versao }), HttpStatusCode.Conflict);
        var parcial = Assert.Single((await ListarAsync("?situacao=parcial")).Itens);
        Assert.Equal((40m, "parcial"), (parcial.Pago, parcial.Situacao));

    }

    private static PagamentoEntrada Pagamento(decimal valor = 100m) => new(valor, "pix", Pago);

    private Task<HttpResponseMessage> PagarAsync(Guid contaId, PagamentoEntrada entrada, string? chave = null)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, $"{Contas}/{contaId}/pagamentos") { Content = JsonContent.Create(entrada) };
        pedido.Headers.Add("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        return _financeiro.SendAsync(pedido);
    }

    private async Task<PagamentoRegistradoResposta> RegistrarAsync(Guid contaId, PagamentoEntrada entrada, string? chave = null) =>
        await LerAsync<PagamentoRegistradoResposta>(await PagarAsync(contaId, entrada, chave), HttpStatusCode.Created);

    private Task<HttpResponseMessage> EstornarAsync(Guid pagamentoId, string? motivo = "Valor errado") =>
        _financeiro.PostAsJsonAsync($"/api/v1/pagamentos/{pagamentoId}/estorno", new EstornoEntrada(motivo));

    [Fact]
    public async Task pagamento_parcial_e_total()
    {
        var conta = Assert.Single(await LancarAsync(Despesa()));
        var parte = await RegistrarAsync(conta.Id, Pagamento(40m) with { Versao = conta.Versao });
        Assert.Equal(("parcial", 40m, "pix"), (parte.Conta.Situacao, parte.Conta.Pago, parte.Pagamento.Forma));
        Assert.False(parte.Conta.Vencida);
        var resto = await RegistrarAsync(conta.Id, Pagamento(60m));
        Assert.Equal(("paga", 100m, false), (resto.Conta.Situacao, resto.Conta.Pago, resto.Conta.Vencida));
        Assert.Equal([40m, 60m], Assert.Single((await ListarAsync("?situacao=paga")).Itens).Pagamentos.Select(p => p.Valor));
        Assert.Empty((await ListarAsync("?situacao=aberta")).Itens);

        var antiga = Assert.Single(await LancarAsync(Despesa() with { Vencimento = new(2026, 1, 1) }));
        Assert.True((await RegistrarAsync(antiga.Id, Pagamento(1m))).Conta.Vencida);
        Assert.Equal(antiga.Id, Assert.Single((await ListarAsync("?situacao=vencida")).Itens).Id);
    }

    [Fact]
    public async Task idempotente()
    {
        var conta = Assert.Single(await LancarAsync(Despesa()));
        var outra = Assert.Single(await LancarAsync(Despesa()));
        var primeiro = await RegistrarAsync(conta.Id, Pagamento(), "chave-1");
        var segundo = await RegistrarAsync(conta.Id, Pagamento(), "chave-1");
        Assert.Equal((primeiro.Pagamento.Id, 100m), (segundo.Pagamento.Id, segundo.Conta.Pago));
        await RecusaAsync(await PagarAsync(conta.Id, Pagamento(10m), "chave-1"), HttpStatusCode.Conflict);
        await RecusaAsync(await PagarAsync(outra.Id, Pagamento(), "chave-1"), HttpStatusCode.Conflict);
        await RecusaAsync(await _financeiro.PostAsJsonAsync($"{Contas}/{outra.Id}/pagamentos", Pagamento()),
            HttpStatusCode.UnprocessableEntity, "chaveIdempotencia");
    }

    [Fact]
    public async Task acima_do_aberto_422()
    {
        var conta = Assert.Single(await LancarAsync(Despesa()));
        foreach (var (entrada, campo) in new (PagamentoEntrada, string)[]
        {
            (Pagamento(100.01m), "valor"), (Pagamento(0m), "valor"), (Pagamento(-1m), "valor"), (Pagamento(1.001m), "valor"),
            (Pagamento() with { Forma = "cheque" }, "forma"), (Pagamento() with { PagoEm = null }, "pagoEm"),
            (Pagamento() with { PagoEm = new(2100, 1, 1) }, "pagoEm"),
        })
            await RecusaAsync(await PagarAsync(conta.Id, entrada), HttpStatusCode.UnprocessableEntity, campo);
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync("UPDATE forma_pagamento SET ativo = false WHERE forma = 'dinheiro'"));
        await RecusaAsync(await PagarAsync(conta.Id, Pagamento() with { Forma = "dinheiro" }), HttpStatusCode.UnprocessableEntity, "forma");

        await RecusaAsync(await PagarAsync(conta.Id, Pagamento() with { Versao = conta.Versao + 1 }), HttpStatusCode.Conflict);
        await RecusaAsync(await PagarAsync(Guid.NewGuid(), Pagamento()), HttpStatusCode.NotFound);
        await RegistrarAsync(conta.Id, Pagamento());
        await RecusaAsync(await PagarAsync(conta.Id, Pagamento(0.01m)), HttpStatusCode.UnprocessableEntity, "valor");

        var cancelada = Assert.Single(await LancarAsync(Despesa()));
        await LerAsync<ContaPagarResposta>(await _financeiro.PostAsJsonAsync($"{Contas}/{cancelada.Id}/cancelamento",
            new ContaPagarCancelamentoEntrada(cancelada.Versao)));
        await RecusaAsync(await PagarAsync(cancelada.Id, Pagamento()), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task estorno_reabre()
    {
        var conta = Assert.Single(await LancarAsync(Despesa()));
        var parte = await RegistrarAsync(conta.Id, Pagamento(40m));
        var resto = await RegistrarAsync(conta.Id, Pagamento(60m));

        await RecusaAsync(await EstornarAsync(resto.Pagamento.Id, " "), HttpStatusCode.UnprocessableEntity, "motivo");
        await RecusaAsync(await EstornarAsync(Guid.NewGuid()), HttpStatusCode.NotFound);
        var estornado = await LerAsync<PagamentoRegistradoResposta>(await EstornarAsync(resto.Pagamento.Id));
        Assert.Equal(("parcial", 40m), (estornado.Conta.Situacao, estornado.Conta.Pago));
        Assert.NotNull(estornado.Pagamento.EstornadoEm);
        // RN98: repetir devolve 200 e não grava de novo, nem sem motivo.
        var repetido = await LerAsync<PagamentoRegistradoResposta>(await EstornarAsync(resto.Pagamento.Id, null));
        Assert.Equal(estornado.Pagamento.EstornadoEm!.Value, repetido.Pagamento.EstornadoEm!.Value, TimeSpan.FromMicroseconds(1));
        Assert.Equal(40m, repetido.Conta.Pago);
        var gravado = await _api.NoBancoAsync(async b => (
            (await b.Pagamentos.SingleAsync(p => p.Id == resto.Pagamento.Id)).MotivoEstorno,
            await b.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM auditoria WHERE registro_id = {resto.Pagamento.Id}").SingleAsync()));
        Assert.Equal(("Valor errado", 2), gravado);

        // Sem pagamento ativo, a conta volta a poder ser mudada e cancelada; o histórico fica.
        Assert.Equal("aberta", (await LerAsync<PagamentoRegistradoResposta>(await EstornarAsync(parte.Pagamento.Id))).Conta.Situacao);
        var nova = await LerAsync<ContaPagarResposta>(await _financeiro.PatchAsJsonAsync($"{Contas}/{conta.Id}", Despesa(80m) with { Versao = conta.Versao }));
        var cancelada = await LerAsync<ContaPagarResposta>(await _financeiro.PostAsJsonAsync($"{Contas}/{conta.Id}/cancelamento",
            new ContaPagarCancelamentoEntrada(nova.Versao)));
        Assert.Equal(("cancelada", 0m, 2), (cancelada.Situacao, cancelada.Pago, cancelada.Pagamentos.Count));
    }

    [Fact]
    public async Task pagamentos_simultaneos_nao_passam_do_aberto()
    {
        var conta = Assert.Single(await LancarAsync(Despesa()));
        var respostas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => PagarAsync(conta.Id, Pagamento(60m))));
        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(4, respostas.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(60m, Assert.Single((await ListarAsync()).Itens).Pago);
    }

    [Fact]
    public async Task banco_recusa_delete()
    {
        var conta = Assert.Single(await LancarAsync(Despesa()));
        await RegistrarAsync(conta.Id, Pagamento(40m));
        foreach (var sql in new[] { "UPDATE pagamento SET valor = 1", "DELETE FROM pagamento", "TRUNCATE pagamento" })
            await Assert.ThrowsAsync<PostgresException>(() => _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync(sql)));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(
            $"INSERT INTO lancamento_caixa (data, valor, descricao, chave_idempotencia) VALUES ({Vence}, -1, 'x', 'k')"));
        await Assert.ThrowsAsync<PostgresException>(() => _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync("DELETE FROM lancamento_caixa")));
    }

    [Fact]
    public async Task categorias()
    {
        var agua = await LerAsync<CategoriaDespesaResposta>(await _financeiro.PostAsJsonAsync(Categorias, new CategoriaDespesaEntrada(" Água ")),
            HttpStatusCode.Created);
        Assert.Equal(("Água", true), (agua.Nome, agua.Ativo));
        await RecusaAsync(await _financeiro.PostAsJsonAsync(Categorias, new CategoriaDespesaEntrada("compras")), HttpStatusCode.Conflict, "nome");
        await RecusaAsync(await _financeiro.PostAsJsonAsync(Categorias, new CategoriaDespesaEntrada(" ")), HttpStatusCode.UnprocessableEntity, "nome");
        await RecusaAsync(await _financeiro.PatchAsJsonAsync($"{Categorias}/{agua.Id}", new CategoriaDespesaEntrada("Compras", true)),
            HttpStatusCode.Conflict, "nome");
        await RecusaAsync(await _financeiro.PatchAsJsonAsync($"{Categorias}/{Guid.NewGuid()}", new CategoriaDespesaEntrada("x", true)),
            HttpStatusCode.NotFound);
        Assert.False((await LerAsync<CategoriaDespesaResposta>(await _financeiro.PatchAsJsonAsync($"{Categorias}/{agua.Id}",
            new CategoriaDespesaEntrada("Água", false)))).Ativo);
        await RecusaAsync(await _financeiro.PostAsJsonAsync(Contas, Despesa() with { CategoriaId = agua.Id }),
            HttpStatusCode.UnprocessableEntity, "categoriaId");
        Assert.Equal(2, (await _financeiro.GetFromJsonAsync<List<CategoriaDespesaResposta>>(Categorias))!.Count);
    }

    // BUG19
    [Fact]
    public async Task filtro_vencida_traz_aberta_e_parcial_vencidas()
    {
        var vencida = Despesa() with { Vencimento = new(2026, 1, 1) };
        var aberta = Assert.Single(await LancarAsync(vencida));
        var parcial = Assert.Single(await LancarAsync(vencida));
        await RegistrarAsync(parcial.Id, Pagamento(40m));
        var paga = Assert.Single(await LancarAsync(vencida));
        await RegistrarAsync(paga.Id, Pagamento(100m));
        var cancelada = Assert.Single(await LancarAsync(vencida));
        await LerAsync<ContaPagarResposta>(await _financeiro.PostAsJsonAsync($"{Contas}/{cancelada.Id}/cancelamento",
            new ContaPagarCancelamentoEntrada(cancelada.Versao)));
        await LancarAsync(Despesa() with { Vencimento = new(2030, 1, 31) });

        var vencidas = (await ListarAsync("?situacao=vencida")).Itens;

        Assert.Equal(new[] { (aberta.Id, "aberta", true), (parcial.Id, "parcial", true) }.OrderBy(x => x.Item1),
            vencidas.Select(c => (c.Id, c.Situacao, c.Vencida)).OrderBy(x => x.Item1));
        var abertas = (await ListarAsync("?situacao=aberta")).Itens.Select(c => c.Id).ToList();
        Assert.Contains(aberta.Id, abertas);
        Assert.Contains(parcial.Id, abertas);
    }

    // BUG19
    [Fact]
    public async Task openapi_contas_pagar_explica_vencida()
    {
        using var doc = JsonDocument.Parse(await _api.CreateClient().GetStringAsync("/openapi/v1.json"));
        var operacao = doc.RootElement.GetProperty("paths").EnumerateObject().SelectMany(c => c.Value.EnumerateObject())
            .Single(o => o.Value.TryGetProperty("operationId", out var id) && id.GetString() == "ListarContasAPagar").Value;
        static string Descricao(JsonElement e) => e.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "";

        var filtro = Descricao(operacao.GetProperty("parameters").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "situacao"));
        Assert.True(filtro.Contains("vencida") && filtro.Contains("atalho"), $"parâmetro situacao sem descrição do atalho vencida: \"{filtro}\"");
        var campos = doc.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("ContaPagarResposta").GetProperty("properties");
        Assert.NotEqual("", Descricao(campos.GetProperty("situacao")));
        Assert.NotEqual("", Descricao(campos.GetProperty("vencida")));
    }

    [Fact]
    public async Task estoque_403()
    {
        var estoque = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Eva", "eva@exemplo.com", "estoque"));
        await RecusaAsync(await estoque.GetAsync(Contas), HttpStatusCode.Forbidden);
        await RecusaAsync(await estoque.PostAsJsonAsync(Contas, Despesa()), HttpStatusCode.Forbidden);
        await RecusaAsync(await estoque.GetAsync(Categorias), HttpStatusCode.Forbidden);
        await RecusaAsync(await estoque.PostAsJsonAsync($"{Contas}/{Guid.NewGuid()}/pagamentos", Pagamento()), HttpStatusCode.Forbidden);
        await RecusaAsync(await estoque.PostAsJsonAsync($"/api/v1/pagamentos/{Guid.NewGuid()}/estorno", new EstornoEntrada("x")),
            HttpStatusCode.Forbidden);
    }

    [Fact]
    public void vencimento_sugerido_pela_condicao()
    {
        var dia = new DateOnly(2026, 12, 20);
        foreach (var (condicao, dias) in new (string?, int)[]
            { ("30 dias", 30), ("Boleto 28 dias", 28), ("30/60/90", 30), ("15", 15), ("10 DDL", 10), ("à vista", 0), ("3x no cartão", 0), (null, 0) })
            Assert.Equal((condicao, dia.AddDays(dias)), (condicao, ContaPagar.VencimentoSugerido(condicao, dia)));
    }

    // BUG10
    [Fact]
    public void prazos_da_condicao()
    {
        var demais = string.Join("/", Enumerable.Range(1, ContaPagar.MaximoDeParcelas + 1));
        foreach (var (condicao, prazos) in new (string?, int[])[]
            { ("30/60", [30, 60]), ("Boleto 30/60/90 dias", [30, 60, 90]), ("0/30", [0, 30]), ("28 dias", [28]), ("à vista", [0]), (null, [0]),
                ("3x no cartão", [0]), ("60/30", [60]), ("30/30", [30]), (demais, [1]), ("30/60 e 90", [30]) })
        {
            var obtido = ContaPagar.Prazos(condicao);
            Assert.True(prazos.SequenceEqual(obtido), $"{condicao ?? "null"}: [{string.Join(", ", obtido)}]");
        }
    }

    [Fact]
    public async Task migracao_aplica_reverte()
    {
        var opcoes = new DbContextOptionsBuilder<MaunzDbContext>()
            .UseNpgsql(await banco.CriarBancoVazioAsync(), MaunzDbContext.MapearEnums).Options;
        await using var contexto = new MaunzDbContext(opcoes);
        var migrador = contexto.GetService<IMigrator>();
        Task<int> Existentes() => contexto.Database.SqlQuery<int>($"""
            SELECT ((SELECT count(*) FROM information_schema.tables WHERE table_name IN ('categoria_despesa', 'conta_pagar', 'pagamento', 'lancamento_caixa'))
                + (SELECT count(*) FROM pg_proc WHERE proname = 'pagamento_so_estorno'))::int AS "Value"
            """).SingleAsync();

        await contexto.MigrarAsync();
        Assert.Equal(5, await Existentes());
        await migrador.MigrateAsync("Producao");
        Assert.Equal(0, await Existentes());
        await contexto.MigrarAsync();
        Assert.Equal(5, await Existentes());
    }
}
