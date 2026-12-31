using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Pagar.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Contas a pagar e despesas (CA136) e a migração ContasPagar. As contas das compras ficam em ComprasTestes (CA137).</summary>
[Collection(BancoColecao.Nome)]
public sealed class PagarTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Contas = "/api/v1/contas-pagar";
    private const string Categorias = "/api/v1/categorias-despesa";
    private static readonly DateOnly Vence = new(2027, 1, 31);

    private ApiFactory _api = null!;
    private HttpClient _financeiro = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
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
        // O pagamento é o P2: a conta paga é simulada no banco.
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(
            $"INSERT INTO pagamento (conta_id, valor, forma, pago_em, chave_idempotencia) VALUES ({conta.Id}, 40, 'pix', {Vence}, 'k')"));

        await RecusaAsync(await _financeiro.PostAsJsonAsync($"{Contas}/{conta.Id}/cancelamento", new ContaPagarCancelamentoEntrada(conta.Versao)),
            HttpStatusCode.Conflict);
        await RecusaAsync(await _financeiro.PatchAsJsonAsync($"{Contas}/{conta.Id}", Despesa() with { Versao = conta.Versao }), HttpStatusCode.Conflict);
        var parcial = Assert.Single((await ListarAsync("?situacao=parcial")).Itens);
        Assert.Equal((40m, "parcial"), (parcial.Pago, parcial.Situacao));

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

    [Fact]
    public async Task estoque_403()
    {
        var estoque = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Eva", "eva@exemplo.com", "estoque"));
        await RecusaAsync(await estoque.GetAsync(Contas), HttpStatusCode.Forbidden);
        await RecusaAsync(await estoque.PostAsJsonAsync(Contas, Despesa()), HttpStatusCode.Forbidden);
        await RecusaAsync(await estoque.GetAsync(Categorias), HttpStatusCode.Forbidden);
    }

    [Fact]
    public void vencimento_sugerido_pela_condicao()
    {
        var dia = new DateOnly(2026, 12, 20);
        foreach (var (condicao, dias) in new (string?, int)[]
            { ("30 dias", 30), ("Boleto 28 dias", 28), ("30/60/90", 30), ("15", 15), ("10 DDL", 10), ("à vista", 0), ("3x no cartão", 0), (null, 0) })
            Assert.Equal((condicao, dia.AddDays(dias)), (condicao, ContaPagar.VencimentoSugerido(condicao, dia)));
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
