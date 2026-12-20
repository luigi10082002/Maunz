using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

[Collection(BancoColecao.Nome)]
public sealed class EuTestes(BancoFixture banco) : IAsyncLifetime
{
    private ApiFactory _api = null!;

    public async Task InitializeAsync() => _api = new ApiFactory(await banco.CriarBancoAsync());

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Sem_token_devolve_401()
    {
        var resposta = await _api.CreateClient().GetAsync("/api/v1/eu");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Token_com_assinatura_errada_devolve_401()
    {
        var cliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Ana", "ana@exemplo.com", "cliente") + "x");

        Assert.Equal(HttpStatusCode.Unauthorized, (await cliente.GetAsync("/api/v1/eu")).StatusCode);
    }

    [Fact]
    public async Task Token_valido_devolve_200_e_cria_o_usuario()
    {
        var sub = Guid.NewGuid();
        var cliente = _api.ClienteCom(GeradorDeToken.Gerar(sub, "Ana Souza", "ana@exemplo.com", "cliente", "papeleiro", "papel_desconhecido"));

        var resposta = await cliente.GetAsync("/api/v1/eu");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var eu = await resposta.Content.ReadFromJsonAsync<EuResposta>();
        Assert.Equal("Ana Souza", eu!.Nome);
        Assert.Equal("ana@exemplo.com", eu.Email);
        Assert.Equal(["cliente", "papeleiro"], eu.Papeis);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Usuarios.CountAsync(u => u.KeycloakSub == sub)));
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Auditorias.CountAsync(a => a.RegistroId == eu.Id)));
    }

    [Fact]
    public async Task Segunda_chamada_nao_duplica_e_atualiza_nome_e_papeis()
    {
        var sub = Guid.NewGuid();
        var primeira = await _api.ClienteCom(GeradorDeToken.Gerar(sub, "Ana", "ana@exemplo.com", "cliente")).GetFromJsonAsync<EuResposta>("/api/v1/eu");

        var segunda = await _api.ClienteCom(GeradorDeToken.Gerar(sub, "Ana Souza", "ana@exemplo.com", "papeleiro")).GetFromJsonAsync<EuResposta>("/api/v1/eu");

        Assert.Equal(primeira!.Id, segunda!.Id);
        Assert.Equal("Ana Souza", segunda.Nome);
        Assert.Equal(["papeleiro"], segunda.Papeis);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Usuarios.CountAsync(u => u.KeycloakSub == sub)));
    }

    [Fact]
    public async Task Chamadas_simultaneas_do_primeiro_acesso_criam_um_so_usuario()
    {
        var sub = Guid.NewGuid();
        var token = GeradorDeToken.Gerar(sub, "Ana", "ana@exemplo.com", "cliente");

        var respostas = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => _api.ClienteCom(token).GetAsync("/api/v1/eu")));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Usuarios.CountAsync(u => u.KeycloakSub == sub)));
    }

    [Fact]
    public async Task Token_sem_email_devolve_400_em_problem_details()
    {
        var cliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Ana", null, "cliente"));

        var resposta = await cliente.GetAsync("/api/v1/eu");

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Rota_de_papeleiro_sem_o_papel_devolve_403_e_com_o_papel_200()
    {
        var semPapel = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Ana", "ana@exemplo.com", "cliente"));
        var comPapel = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));

        Assert.Equal(HttpStatusCode.Forbidden, (await semPapel.GetAsync("/teste/papeleiro")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await comPapel.GetAsync("/teste/papeleiro")).StatusCode);
    }

    [Fact]
    public async Task Saude_e_openapi_sao_publicos()
    {
        var cliente = _api.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await cliente.GetAsync("/saude")).StatusCode);
        var openapi = await cliente.GetStringAsync("/openapi/v1.json");
        Assert.Contains("/api/v1/eu", openapi);
    }
}
