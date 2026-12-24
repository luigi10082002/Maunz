using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

[Collection(BancoColecao.Nome)]
public sealed class PapeisTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/papeis";
    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _papeleiro = Como("papeleiro");
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private HttpClient Como(string papel) => _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Ana", "ana@exemplo.com", papel));

    private async Task<PapelResposta> CadastrarAsync(string nome)
    {
        var resposta = await _papeleiro.PostAsJsonAsync(Rota, new PapelEntrada(nome, 90, 0.11m));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<PapelResposta>())!;
    }

    private static async Task<IEnumerable<string>> CamposComErroAsync(HttpResponseMessage resposta)
    {
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!.Keys.Order();
    }

    [Fact]
    public async Task Cadastra_lista_busca_e_edita_com_auditoria()
    {
        var criado = await CadastrarAsync(" Sulfite ");
        await CadastrarAsync("Pólen");
        Assert.Equal("Sulfite", criado.Nome);
        var lista = await _papeleiro.GetFromJsonAsync<ListaPaginada<PapelResposta>>($"{Rota}?q=sulf");
        Assert.Equal([criado], lista!.Itens);

        var editado = await _papeleiro.PatchAsJsonAsync($"{Rota}/{criado.Id}", new PapelEntrada("Sulfite", 90, 0.115m, criado.Versao));

        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);
        var depois = (await _papeleiro.GetFromJsonAsync<PapelResposta>($"{Rota}/{criado.Id}"))!;
        Assert.Equal(0.115m, depois.EspessuraFolhaMm);
        Assert.NotEqual(criado.Versao, depois.Versao);
        var alteracoes = await _api.NoBancoAsync(b => b.Auditorias.Where(a => a.RegistroId == criado.Id).OrderBy(a => a.CriadoEm).Select(a => a.Alteracoes).ToListAsync());
        Assert.Equal(2, alteracoes.Count);
        Assert.Contains("espessura_folha_mm", alteracoes[1]);
    }

    [Fact]
    public async Task Versao_antiga_nao_altera()
    {
        var criado = await CadastrarAsync("Sulfite");
        await _papeleiro.PatchAsJsonAsync($"{Rota}/{criado.Id}", new PapelEntrada("Sulfite A", 90, 0.11m, criado.Versao));

        var resposta = await _papeleiro.PatchAsJsonAsync($"{Rota}/{criado.Id}", new PapelEntrada("Sulfite B", 90, 0.11m, criado.Versao));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("Sulfite A", (await _papeleiro.GetFromJsonAsync<PapelResposta>($"{Rota}/{criado.Id}"))!.Nome);
    }

    [Fact]
    public async Task Campos_invalidos_e_nome_repetido_apontam_o_campo()
    {
        var invalido = await _papeleiro.PostAsJsonAsync(Rota, new PapelEntrada(" ", 0, 0.1234m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalido.StatusCode);
        Assert.Equal(["espessuraFolhaMm", "gramatura", "nome"], await CamposComErroAsync(invalido));

        await CadastrarAsync("Sulfite");
        var repetido = await _papeleiro.PostAsJsonAsync(Rota, new PapelEntrada("Sulfite", 75, 0.1m));
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Equal(["nome"], await CamposComErroAsync(repetido));
    }

    [Fact]
    public async Task Nao_ha_exclusao()
    {
        var criado = await CadastrarAsync("Sulfite");

        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await _papeleiro.DeleteAsync($"{Rota}/{criado.Id}")).StatusCode);
    }

    [Fact]
    public async Task So_o_papeleiro_acessa()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().GetAsync(Rota)).StatusCode);
        foreach (var papel in new[] { "estoque", "cliente" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Como(papel).GetAsync(Rota)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Como(papel).PostAsJsonAsync(Rota, new PapelEntrada("X", 90, 0.1m))).StatusCode);
        }
    }
}
