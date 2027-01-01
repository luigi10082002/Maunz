using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Testes.Apoio;

namespace Maunz.Api.Testes;

[Collection(BancoColecao.Nome)]
public sealed class ApoioTestes(BancoFixture banco) : IAsyncLifetime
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
}
