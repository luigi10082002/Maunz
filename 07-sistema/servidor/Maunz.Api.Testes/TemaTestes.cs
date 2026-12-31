using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Maunz.Api.Testes.Apoio;
using NetVips;

namespace Maunz.Api.Testes;

/// <summary>Tema configurável (S12 P3: CA228 e CA229), com PostgreSQL e MinIO reais e um tema inventado.</summary>
[Collection(BancoColecao.Nome)]
public sealed class TemaTestes(BancoFixture banco, MinioFixture minio) : IClassFixture<MinioFixture>, IAsyncLifetime
{
    private const string Tema = """
        {"versao_formato":1,"cores":{"marca":"#2E7D5B","tinta":"#101820"},"situacoes_do_pedido":{"pronto":{"fundo":"#E0F2E9","texto":"#14532D"}},
         "fontes":{"titulo":{"familia":"Nunito"}},"forma":{"raio_botao":"4px"}}
        """;

    private ApiFactory _api = null!;

    public async Task InitializeAsync() => _api = new ApiFactory(await banco.CriarBancoAsync(), extra: minio.Configuracao(300));

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private HttpClient Como(string papel) => _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Pessoa", $"{Guid.NewGuid():N}@exemplo.com", papel));

    private Task<TemaResposta> LerAsync() => _api.CreateClient().GetFromJsonAsync<TemaResposta>("/api/v1/tema")!;

    private static byte[] Imagem(string formato)
    {
        using var preto = Image.Black(1200, 300, bands: 3);
        using var marcado = preto.Mutate(m => m.Set(GValue.GStrType, "exif-ifd0-Artist", "segredo"));
        return marcado.WriteToBuffer(formato);
    }

    private async Task<HttpResponseMessage> SalvarAsync(HttpClient quem, string tema = Tema, byte[]? logo = null, uint? versao = null)
    {
        var corpo = new MultipartFormDataContent { { new StringContent(tema), "tema" } };
        corpo.Add(new StringContent((versao ?? (await LerAsync()).Versao).ToString()), "versao");
        if (logo is not null)
        {
            var arquivo = new ByteArrayContent(logo);
            arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/png"); // o tipo declarado não vale: confere o conteúdo
            corpo.Add(arquivo, "logotipo", "logo.png");
        }
        return await quem.PutAsync("/api/v1/tema", corpo);
    }

    [Theory] // CA228
    [InlineData(".png")]
    [InlineData(".jpg")]
    [InlineData(".webp")]
    public async Task tema_salvo_aplica(string formato)
    {
        var resposta = await SalvarAsync(Como("papeleiro"), logo: Imagem(formato));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);

        var tema = await LerAsync();
        Assert.Equal("#2E7D5B", tema.Tema.GetProperty("cores").GetProperty("marca").GetString());
        Assert.Equal("Nunito", tema.Tema.GetProperty("fontes").GetProperty("titulo").GetProperty("familia").GetString());

        var logo = await _api.CreateClient().GetAsync(tema.Logotipo);
        Assert.Equal("image/png", logo.Content.Headers.ContentType!.MediaType);
        using var imagem = Image.NewFromBuffer(await logo.Content.ReadAsByteArrayAsync());
        Assert.Equal((800, 200), (imagem.Width, imagem.Height));
        Assert.DoesNotContain(imagem.GetFields(), c => c.StartsWith("exif"));

        // Salvar de novo sem arquivo mantém o logotipo; restaurar volta ao neutro e o apaga.
        Assert.Equal(HttpStatusCode.OK, (await SalvarAsync(Como("papeleiro"))).StatusCode);
        Assert.Equal(tema.Logotipo, (await LerAsync()).Logotipo);
        var versao = (await LerAsync()).Versao;
        Assert.Equal(HttpStatusCode.OK, (await Como("papeleiro").DeleteAsync($"/api/v1/tema?versao={versao}")).StatusCode);
        var neutro = await LerAsync();
        Assert.Null(neutro.Logotipo);
        Assert.False(neutro.Tema.TryGetProperty("cores", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await _api.CreateClient().GetAsync("/api/v1/tema/logo")).StatusCode);
    }

    [Fact] // CA228
    public async Task tema_publico_sem_login()
    {
        await SalvarAsync(Como("papeleiro"), logo: Imagem(".png"));
        var anonimo = _api.CreateClient();

        var tema = await anonimo.GetAsync("/api/v1/tema");
        Assert.Equal(HttpStatusCode.OK, tema.StatusCode);
        var corpo = await tema.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(["logotipo", "nome", "tema", "versao"], corpo.EnumerateObject().Select(p => p.Name).Order());
        Assert.Equal(HttpStatusCode.OK, (await anonimo.GetAsync(corpo.GetProperty("logotipo").GetString())).StatusCode);
    }

    [Theory] // CA229
    [InlineData("""{"versao_formato":1,"css":"body{}"}""", "tema.css")]
    [InlineData("""{"versao_formato":1,"forma":{"sombra":"0 0 1px red"}}""", "tema.forma.sombra")]
    [InlineData("""{"versao_formato":1,"cores":{"marca":"red"}}""", "tema.cores.marca")]
    [InlineData("""{"versao_formato":1,"cores":{"marca":"#000000;x:url(a)"}}""", "tema.cores.marca")]
    [InlineData("""{"versao_formato":1,"cores":{"outra":"#000000"}}""", "tema.cores.outra")]
    [InlineData("""{"versao_formato":1,"fontes":{"texto":{"familia":"Comic Sans MS"}}}""", "tema.fontes.texto.familia")]
    [InlineData("""{"versao_formato":1,"forma":{"alvo_toque_min":"20px"}}""", "tema.forma.alvo_toque_min")]
    [InlineData("""{"versao_formato":2}""", "tema.versao_formato")]
    [InlineData("""{"cores":{}}""", "tema.versao_formato")]
    [InlineData("""[1]""", "tema")]
    [InlineData("nada", "tema")]
    public async Task tema_invalido_422(string tema, string campo)
    {
        var antes = await LerAsync();
        var resposta = await SalvarAsync(Como("papeleiro"), tema, Imagem(".png"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.True((await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty(campo, out _));
        Assert.Equal(antes.Versao, (await LerAsync()).Versao);
    }

    [Theory] // CA229
    [InlineData("""<svg xmlns="http://www.w3.org/2000/svg" width="10" height="10"><script>alert(1)</script></svg>""")]
    [InlineData("GIF89a-qualquer")]
    [InlineData("texto")]
    public async Task logotipo_svg_recusado(string conteudo)
    {
        var antes = await LerAsync();
        var resposta = await SalvarAsync(Como("papeleiro"), logo: System.Text.Encoding.UTF8.GetBytes(conteudo));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal(antes.Versao, (await LerAsync()).Versao);
        Assert.False((await LerAsync()).Tema.TryGetProperty("cores", out _));
    }

    [Fact] // CA229
    public async Task sem_tema_usa_neutro()
    {
        var tema = await LerAsync();
        Assert.Equal("""{"versao_formato":1}""", JsonSerializer.Serialize(tema.Tema));
        Assert.Null(tema.Logotipo);
    }

    [Fact] // CA229
    public async Task tema_sem_papeleiro_403()
    {
        foreach (var papel in new[] { "cliente", "estoque", "financeiro", "admin" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await SalvarAsync(Como(papel))).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await Como(papel).DeleteAsync("/api/v1/tema?versao=1")).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await SalvarAsync(_api.CreateClient())).StatusCode);
    }

    [Fact]
    public async Task tema_409_versao()
    {
        var versao = (await LerAsync()).Versao;
        Assert.Equal(HttpStatusCode.OK, (await SalvarAsync(Como("papeleiro"), versao: versao)).StatusCode);

        Assert.Equal(HttpStatusCode.Conflict, (await SalvarAsync(Como("papeleiro"), """{"versao_formato":1}""", versao: versao)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Como("papeleiro").DeleteAsync($"/api/v1/tema?versao={versao}")).StatusCode);
        Assert.Equal("#2E7D5B", (await LerAsync()).Tema.GetProperty("cores").GetProperty("marca").GetString());
    }
}
