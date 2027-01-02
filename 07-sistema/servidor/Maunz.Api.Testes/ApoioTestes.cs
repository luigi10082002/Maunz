using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Maunz.Api.Testes;

public sealed class ApoioTestes(BancoFixture banco) : IAsyncLifetime, IClassFixture<BancoFixture>
{
    private ApiFactory _api = null!;

    public async Task InitializeAsync() => _api = new ApiFactory(await banco.CriarBancoAsync());

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private HttpClient Como(string papel) => _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Ana", "ana@exemplo.com", papel));

    [Fact]
    public async Task Papeleiro_le_as_fontes_em_ordem_de_nome()
    {
        await _api.NoBancoAsync(async b =>
        {
            b.Fontes.AddRange(new Fonte(Guid.NewGuid(), "Zeta", "z.woff2", "OFL"), new Fonte(Guid.NewGuid(), "Alfa", "a.woff2", "OFL"));
            return await b.SaveChangesAsync();
        });

        var nomes = (await Como("papeleiro").GetFromJsonAsync<List<FonteResposta>>("/api/v1/fontes"))!.Select(f => f.Nome).ToList();

        // Junto das que vêm com o sistema (RN137).
        Assert.Equal(["Alfa", "Convite", "Zeta"], nomes.Where(n => n is "Zeta" or "Convite" or "Alfa"));
    }

    [Theory]
    [InlineData("/api/v1/fontes")]
    public async Task So_o_papeleiro_le(string rota)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().GetAsync(rota)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Como("estoque").GetAsync(rota)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Como("cliente").GetAsync(rota)).StatusCode);
    }

    [Fact]
    public async Task bancos_de_teste_nao_se_misturam()
    {
        var cenario = await CenarioDePedido.SemearAsync(_api);
        var gravado = await _api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Ana Souza", "ana@exemplo.com")).PostAsJsonAsync("/api/v1/pedidos", new PedidoEntrada(Itens: [cenario.Item()]));
        await CenarioDePedido.LerAsync<object>(gravado, HttpStatusCode.Created);

        await using var outra = new ApiFactory(await banco.CriarBancoAsync());

        Assert.Equal(1, await _api.NoBancoAsync(b => b.Pedidos.CountAsync()));
        Assert.Equal(0, await outra.NoBancoAsync(b => b.Pedidos.CountAsync()));
        Assert.Equal(0, await outra.NoBancoAsync(b => b.Modelos.CountAsync(m => m.Id == cenario.Modelo)));
    }

    [Fact]
    public async Task bancos_em_paralelo()
    {
        var conexoes = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => banco.CriarBancoAsync()));

        Assert.Equal(10, conexoes.Select(c => new NpgsqlConnectionStringBuilder(c).Database).Distinct().Count());
        foreach (var texto in conexoes)
        {
            await using var conexao = new NpgsqlConnection(texto);
            await conexao.OpenAsync();
        }
    }
}
