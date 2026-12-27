using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

[Collection(BancoColecao.Nome)]
public sealed class FormasPagamentoTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/formas-pagamento";
    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _papeleiro = Pessoa("papeleiro");
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private HttpClient Pessoa(string papel) => _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), papel, $"{papel}@exemplo.com", papel));

    private async Task<FormaPagamentoResposta> FormaAsync(string forma) =>
        (await _papeleiro.GetFromJsonAsync<List<FormaPagamentoResposta>>(Rota))!.Single(f => f.Forma == forma);

    private static async Task<string[]> CamposAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order().ToArray();
    }

    // CA103
    [Fact]
    public async Task patch_forma_200()
    {
        var cartao = await FormaAsync("cartao_credito");

        var resposta = await _papeleiro.PatchAsJsonAsync($"{Rota}/cartao_credito", new FormaPagamentoEntrada(false, 12, cartao.Versao));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var salvo = await FormaAsync("cartao_credito");
        Assert.Equal((false, (short)12), (salvo.Ativo, salvo.MaximoParcelas));
        Assert.NotEqual(cartao.Versao, salvo.Versao);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Auditorias.CountAsync(a => a.Tabela == "forma_pagamento")));

        var financeiro = Pessoa("financeiro");
        Assert.Equal(HttpStatusCode.OK, (await financeiro.PatchAsJsonAsync($"{Rota}/cartao_credito", new FormaPagamentoEntrada(true, 12, salvo.Versao))).StatusCode);
    }

    // CA103
    [Fact]
    public async Task patch_versao_antiga_409()
    {
        var pix = await FormaAsync("pix");
        await _papeleiro.PatchAsJsonAsync($"{Rota}/pix", new FormaPagamentoEntrada(false, 1, pix.Versao));

        var resposta = await _papeleiro.PatchAsJsonAsync($"{Rota}/pix", new FormaPagamentoEntrada(true, 1, pix.Versao));

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.False((await FormaAsync("pix")).Ativo);
    }

    // CA103
    [Fact]
    public async Task parcelas_fora_1_24_422()
    {
        var versao = (await FormaAsync("cartao_credito")).Versao;

        foreach (var parcelas in new[] { 0, 25 })
            Assert.Equal(["maximoParcelas"], await CamposAsync(await _papeleiro.PatchAsJsonAsync($"{Rota}/cartao_credito", new FormaPagamentoEntrada(true, parcelas, versao))));
        Assert.Equal(["maximoParcelas"], await CamposAsync(await _papeleiro.PatchAsJsonAsync($"{Rota}/pix", new FormaPagamentoEntrada(true, 2, (await FormaAsync("pix")).Versao))));
        Assert.Equal(["ativo", "maximoParcelas", "versao"], await CamposAsync(await _papeleiro.PatchAsJsonAsync($"{Rota}/pix", new FormaPagamentoEntrada(null, null))));
    }

    [Fact]
    public async Task Forma_desconhecida_404()
    {
        foreach (var forma in new[] { "cheque", "3", "CartaoCredito" })
            Assert.Equal(HttpStatusCode.NotFound, (await _papeleiro.PatchAsJsonAsync($"{Rota}/{forma}", new FormaPagamentoEntrada(true, 1, 1))).StatusCode);
    }

    // CA103
    [Fact]
    public async Task cliente_403()
    {
        foreach (var cliente in new[] { Pessoa("cliente"), Pessoa("estoque") })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync(Rota)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await cliente.PatchAsJsonAsync($"{Rota}/pix", new FormaPagamentoEntrada(false, 1, 1))).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().GetAsync(Rota)).StatusCode);
    }
}
