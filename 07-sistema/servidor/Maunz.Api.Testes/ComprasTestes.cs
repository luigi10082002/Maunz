using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Banco e embalagem de Compras (CA119).</summary>
[Collection(BancoColecao.Nome)]
public sealed partial class ComprasTestes(BancoFixture banco) : IAsyncLifetime
{
    private ApiFactory _api = null!;
    private HttpClient _estoque = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _estoque = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Eva", "eva@exemplo.com", "estoque"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private async Task<(Guid Insumo, Guid Fornecedor)> CadastrarAsync() =>
        await _api.NoBancoAsync(async b =>
        {
            var insumo = new Insumo("Fita", UnidadeMedida.M, 0.5m, 0m, null, DateTimeOffset.UtcNow);
            var fornecedor = new Fornecedor("Norte", null, null, null, null, null, null, null, DateTimeOffset.UtcNow);
            b.AddRange(insumo, fornecedor);
            await b.SaveChangesAsync();
            return (insumo.Id, fornecedor.Id);
        });

    private Task<HttpResponseMessage> Substituir(Guid insumo, int versao, Guid fornecedor, decimal? embalagem) =>
        _estoque.PutAsJsonAsync($"/api/v1/insumos/{insumo}/fornecedores",
            new InsumoFornecedoresEntrada([new(fornecedor, "F-1", 2m, true, embalagem)], versao));

    private static async Task<InsumoResposta> LerAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<InsumoResposta>())!;
    }

    [Fact]
    public async Task migracao_aplica_reverte()
    {
        var opcoes = new DbContextOptionsBuilder<MaunzDbContext>()
            .UseNpgsql(await banco.CriarBancoVazioAsync(), MaunzDbContext.MapearEnums).Options;
        await using var contexto = new MaunzDbContext(opcoes);
        var migrador = contexto.GetService<IMigrator>();
        Task<int> Existentes() => contexto.Database.SqlQuery<int>($"""
            SELECT ((SELECT count(*) FROM information_schema.tables WHERE table_name IN ('compra', 'compra_item', 'compra_item_pedido', 'compra_recebimento', 'movimento_estoque'))
                + (SELECT count(*) FROM pg_type WHERE typname IN ('status_compra', 'tipo_movimento'))
                + (SELECT count(*) FROM information_schema.columns WHERE table_name = 'insumo_fornecedor' AND column_name = 'quantidade_por_embalagem'))::int AS "Value"
            """).SingleAsync();

        await contexto.MigrarAsync();
        Assert.Equal(8, await Existentes());
        await migrador.MigrateAsync("Anonimizacao");
        Assert.Equal(0, await Existentes());
        await contexto.MigrarAsync();
        Assert.Equal(8, await Existentes());
    }

    [Fact]
    public async Task embalagem_zero_422()
    {
        var (insumo, fornecedor) = await CadastrarAsync();

        foreach (var embalagem in new[] { 0m, -1m, 0.0001m })
        {
            var resposta = await Substituir(insumo, 1, fornecedor, embalagem);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
            using var corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            Assert.True(corpo.RootElement.GetProperty("errors").TryGetProperty("fornecedores[0].quantidadePorEmbalagem", out _));
        }
        // O banco também recusa.
        await LerAsync(await Substituir(insumo, 1, fornecedor, null));
        await Assert.ThrowsAsync<PostgresException>(() => _api.NoBancoAsync(b =>
            b.Database.ExecuteSqlAsync($"UPDATE insumo_fornecedor SET quantidade_por_embalagem = 0 WHERE insumo_id = {insumo}")));
    }

    // CA63
    [Fact]
    public async Task put_fornecedores_mantem_contrato()
    {
        var (insumo, fornecedor) = await CadastrarAsync();

        // Sem o campo, como antes da embalagem: vale 1.
        var semCampo = await LerAsync(await _estoque.PutAsJsonAsync($"/api/v1/insumos/{insumo}/fornecedores",
            new { fornecedores = new[] { new { fornecedorId = fornecedor, preferido = true } }, versao = 1 }));
        Assert.Equal(1m, Assert.Single(semCampo.Fornecedores).QuantidadePorEmbalagem);

        var comCampo = await LerAsync(await Substituir(insumo, semCampo.Versao, fornecedor, 10m));
        Assert.Equal(10m, Assert.Single(comCampo.Fornecedores).QuantidadePorEmbalagem);

        // Repetir não mexe na versão, com ou sem o campo; sem ele a embalagem gravada fica.
        foreach (var embalagem in new decimal?[] { 10m, null })
        {
            var repetido = await LerAsync(await Substituir(insumo, comCampo.Versao, fornecedor, embalagem));
            Assert.Equal(comCampo.Versao, repetido.Versao);
            Assert.Equal(10m, Assert.Single(repetido.Fornecedores).QuantidadePorEmbalagem);
        }
    }

    [Fact]
    public async Task movimento_nao_altera_nem_apaga()
    {
        var (insumo, _) = await CadastrarAsync();
        await _api.NoBancoAsync(async b =>
        {
            b.MovimentosEstoque.Add(new MovimentoEstoque(insumo, TipoMovimento.EntradaCompra, 10m, 0.5m, null, null, null, null, DateTimeOffset.UtcNow));
            return await b.SaveChangesAsync();
        });

        foreach (var sql in new[] { "UPDATE movimento_estoque SET quantidade = 1", "DELETE FROM movimento_estoque", "TRUNCATE movimento_estoque" })
        {
            var erro = await Assert.ThrowsAsync<PostgresException>(() => _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync(sql)));
            Assert.Contains("só aceita inclusão", erro.MessageText);
        }
        Assert.Equal(10m, await _api.NoBancoAsync(b => b.MovimentosEstoque.Select(m => m.Quantidade).SingleAsync()));
    }
}
