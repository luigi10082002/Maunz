using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Arquivos.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using NetVips;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>Fotos do cliente (S4 P7, CA99 e CA100), com PostgreSQL e MinIO reais. Só imagens geradas aqui.</summary>
[Collection(BancoColecao.Nome)]
public sealed class ArquivosTestes(BancoFixture banco, MinioFixture minio) : IAsyncLifetime, IClassFixture<MinioFixture>
{
    private const string Rota = "/api/v1/pedidos", Arquivos = "/api/v1/arquivos";
    private const int Validade = 3;

    private ApiFactory _api = null!;
    private CenarioDePedido _c = null!;
    private HttpClient _papeleiro = null!, _ana = null!, _bia = null!;
    private static readonly HttpClient Navegador = new(); // baixa pelo link, sem token nenhum

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync(), extra: minio.Configuracao(Validade));
        _c = await SemearAsync(_api);
        // Área de imagem de 254 x 254 mm só na frente: 2000 px são exatamente 200 dpi.
        await _api.NoBancoAsync(async b =>
        {
            var parte = new Parte(Guid.NewGuid(), _c.Modelo, "fundo", "Foto de fundo", PermissaoParte.Livre, false, 2);
            b.AddRange(parte, new AreaPersonalizavel(Guid.NewGuid(), parte.Id, FacePeca.Frente, TipoArea.Imagem, 0m, 0m, 254m, 254m, true, false, 1, null, null, null));
            return await b.SaveChangesAsync();
        });
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        _ana = _api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Ana", "ana@exemplo.com"));
        _bia = _api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Bia", "bia@exemplo.com"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private static byte[] Jpeg(int largura = 40, int altura = 30)
    {
        using var preta = Image.Black(largura, altura, bands: 3);
        return preta.JpegsaveBuffer();
    }

    private static Task<HttpResponseMessage> PostarAsync(HttpClient quem, byte[] conteudo, string nome = "foto.jpg", string? tipo = null)
    {
        var arquivo = new ByteArrayContent(conteudo);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        var corpo = new MultipartFormDataContent { { arquivo, "arquivo", nome } };
        if (tipo is not null) corpo.Add(new StringContent(tipo), "tipo");
        return quem.PostAsync(Arquivos, corpo);
    }

    private static async Task<ArquivoResposta> EnviarFotoAsync(HttpClient quem, byte[]? conteudo = null, string? tipo = null) =>
        await LerAsync<ArquivoResposta>(await PostarAsync(quem, conteudo ?? Jpeg(), tipo: tipo), HttpStatusCode.Created);

    private static async Task<string> ErroAsync(HttpResponseMessage resposta)
    {
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.StatusCode == HttpStatusCode.UnprocessableEntity, $"{resposta.StatusCode}: {corpo}");
        using var json = System.Text.Json.JsonDocument.Parse(corpo);
        return string.Join(" | ", json.RootElement.GetProperty("errors").EnumerateObject()
            .SelectMany(c => c.Value.EnumerateArray().Select(m => $"{c.Name}: {m.GetString()}")));
    }

    private ItemEntrada ItemCom(Guid foto, decimal? zoom = null) =>
        new(_c.Modelo, 1, [_c.Azul], new(null, new(Frente: new(foto, zoom))));

    private async Task<PedidoResposta> RascunhoAsync(HttpClient quem, ItemEntrada item) =>
        await LerAsync<PedidoResposta>(await quem.PostAsJsonAsync(Rota, new PedidoEntrada(Itens: [item])), HttpStatusCode.Created);

    private static Task<HttpResponseMessage> PostarEnvioAsync(HttpClient quem, PedidoResposta p) =>
        quem.PostAsJsonAsync($"{Rota}/{p.Id}/envio", new EnvioEntrada(true, p.Total, p.Versao));

    private Task<List<Guid>> VinculosAsync(Guid pedido) => _api.NoBancoAsync(b =>
        (from a in b.ItemArquivos
         join i in b.Itens on a.ItemId equals i.Id
         join v in b.PedidoVersoes on i.VersaoId equals v.Id
         where v.PedidoId == pedido
         select a.ArquivoId).ToListAsync());

    [Fact]
    public async Task CA99_copia_sem_GPS_nem_EXIF_e_com_a_orientacao_aplicada()
    {
        byte[] original;
        using (var preta = Image.Black(300, 200, bands: 3))
        using (var comDados = preta.Mutate(m =>
        {
            m.Set(GValue.GStrType, "exif-ifd0-Make", "Camera de teste");
            m.Set(GValue.GStrType, "exif-ifd3-GPSLatitudeRef", "S (S, ASCII, 2 components, 2 bytes)");
            m.Set(GValue.GStrType, "exif-ifd3-GPSLatitude", "23/1 33/1 0/1 (23, 33, 0, Rational, 3 components, 24 bytes)");
            m.Set(GValue.GIntType, "orientation", 6); // girada 90 graus
        }))
            original = comDados.JpegsaveBuffer();
        using (var lida = Image.NewFromBuffer(original))
            Assert.Contains(lida.GetFields(), f => f.Contains("GPSLatitude"));

        var enviada = await EnviarFotoAsync(_ana, original);

        Assert.Equal((200, 300), (enviada.LarguraPx, enviada.AlturaPx));
        var bytes = await Navegador.GetByteArrayAsync(enviada.Url);
        using var copia = Image.NewFromBuffer(bytes);
        Assert.Equal((200, 300), (copia.Width, copia.Height));
        Assert.DoesNotContain(copia.GetFields(), f => f.StartsWith("exif") || f.StartsWith("xmp") || f.StartsWith("iptc") || f == "orientation");
        Assert.Equal(-1, bytes.AsSpan().IndexOf("Exif"u8));
        Assert.Equal(bytes.Length, enviada.TamanhoBytes);
    }

    [Fact]
    public async Task Impressao_mantem_o_perfil_de_cor_sem_GPS_e_so_o_papeleiro_baixa()
    {
        byte[] original;
        using (var vermelho = Image.Black(60, 40, bands: 3).NewFromImage(200, 40, 40).Copy(interpretation: Enums.Interpretation.Srgb))
        using (var p3 = vermelho.IccTransform("p3", inputProfile: "srgb"))
        using (var comDados = p3.Mutate(m =>
        {
            m.Set(GValue.GStrType, "exif-ifd3-GPSLatitude", "23/1 33/1 0/1 (23, 33, 0, Rational, 3 components, 24 bytes)");
            m.Set(GValue.GIntType, "orientation", 6);
        }))
            original = comDados.JpegsaveBuffer(q: 100);
        var foto = await EnviarFotoAsync(_ana, original);

        Assert.Equal(HttpStatusCode.Forbidden, (await _ana.GetAsync($"{Arquivos}/{foto.Id}/impressao")).StatusCode);
        var link = await _papeleiro.GetFromJsonAsync<LinkTemporario>($"{Arquivos}/{foto.Id}/impressao");
        var bytes = await Navegador.GetByteArrayAsync(link!.Url);

        using var impressao = Image.NewFromBuffer(bytes);
        Assert.Equal((40, 60), (impressao.Width, impressao.Height));
        Assert.Contains("icc-profile-data", impressao.GetFields());
        Assert.DoesNotContain(impressao.GetFields(), f => f.StartsWith("exif") || f.StartsWith("xmp") || f == "orientation");
        Assert.Equal(-1, bytes.AsSpan().IndexOf("Exif"u8));
        // Os pixels continuam no espaço original (P3): o vermelho tem número menor que no sRGB.
        Assert.InRange(impressao.Getpoint(5, 5)[0], 180, 188);
    }

    [Fact]
    public async Task PUT_sem_fundos_mantem_a_foto_e_vazio_ou_face_nula_remove()
    {
        var foto = await EnviarFotoAsync(_ana);
        var p = await RascunhoAsync(_ana, ItemCom(foto.Id));
        async Task GravarAsync(PersonalizacaoEntrada? personalizacao) => p = await LerAsync<PedidoResposta>(await _ana.PutAsJsonAsync(
            $"{Rota}/{p.Id}/itens", new ItensEntrada([new(_c.Modelo, 2, [_c.Azul], personalizacao, p.Itens[0].Id)], p.Versao)));

        foreach (var semFundos in new PersonalizacaoEntrada?[] { new("Com laço"), null })
        {
            await GravarAsync(semFundos);
            Assert.Equal(foto.Id, p.Itens[0].Personalizacao.Fundos!.Frente!.ArquivoId);
            Assert.Equal([foto.Id], await VinculosAsync(p.Id));
        }

        foreach (var semFoto in new FundosEntrada[] { new(), new(Frente: null) })
        {
            await GravarAsync(new(null, new(Frente: new(foto.Id))));
            await GravarAsync(new(null, semFoto));
            Assert.Null(p.Itens[0].Personalizacao.Fundos);
            Assert.Empty(await VinculosAsync(p.Id));
        }
    }

    [Fact]
    public async Task Cor_com_perfil_vira_sRGB_e_PNG_continua_PNG()
    {
        byte[] original;
        using (var vermelho = Image.Black(20, 20, bands: 3).NewFromImage(200, 40, 40).Copy(interpretation: Enums.Interpretation.Srgb))
        using (var p3 = vermelho.IccTransform("p3", inputProfile: "srgb"))
            original = p3.PngsaveBuffer();

        var enviada = await EnviarFotoAsync(_ana, original);

        Assert.Equal("image/png", enviada.Mime);
        using var copia = Image.NewFromBuffer(await Navegador.GetByteArrayAsync(enviada.Url));
        Assert.DoesNotContain("icc-profile-data", copia.GetFields());
        var cor = copia.Getpoint(5, 5);
        Assert.InRange(cor[0], 197, 203);
        Assert.InRange(cor[1], 37, 43);
    }

    [Fact]
    public async Task Sem_link_nao_ha_acesso_e_o_link_vence()
    {
        var foto = await EnviarFotoAsync(_ana);
        Assert.Equal(HttpStatusCode.OK, (await Navegador.GetAsync(foto.Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Navegador.GetAsync(foto.Url.Split('?')[0])).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Navegador.GetAsync($"{minio.Endereco}/maunz")).StatusCode);

        await Task.Delay(TimeSpan.FromSeconds(Validade + 2));

        Assert.Equal(HttpStatusCode.Forbidden, (await Navegador.GetAsync(foto.Url)).StatusCode);
        var novo = await _ana.GetFromJsonAsync<LinkTemporario>($"{Arquivos}/{foto.Id}/link");
        Assert.Equal(HttpStatusCode.OK, (await Navegador.GetAsync(novo!.Url)).StatusCode);
    }

    [Fact]
    public async Task CA99_outra_pessoa_recebe_404()
    {
        var foto = await EnviarFotoAsync(_ana);

        Assert.Equal(HttpStatusCode.NotFound, (await _bia.GetAsync($"{Arquivos}/{foto.Id}/link")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _ana.GetAsync($"{Arquivos}/{Guid.NewGuid()}/link")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _papeleiro.GetAsync($"{Arquivos}/{foto.Id}/link")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().GetAsync($"{Arquivos}/{foto.Id}/link")).StatusCode);
        // Nem usar a foto alheia num pedido próprio.
        var recusa = await _bia.PostAsJsonAsync(Rota, new PedidoEntrada(Itens: [ItemCom(foto.Id)]));
        Assert.Equal("itens[0].personalizacao.fundos.frente.arquivoId: Foto não encontrada.", await ErroAsync(recusa));
    }

    [Fact]
    public async Task Recusa_tipo_falso_arquivo_cortado_bomba_e_tamanho()
    {
        Assert.Contains("Envie uma foto JPEG ou PNG.", await ErroAsync(await PostarAsync(_ana, "isto não é uma foto"u8.ToArray())));
        Assert.Contains("Envie uma foto JPEG ou PNG.", await ErroAsync(await PostarAsync(_ana, "GIF89a...."u8.ToArray())));
        Assert.Contains("Não foi possível ler", await ErroAsync(await PostarAsync(_ana, Jpeg(400, 400)[..400])));
        byte[] bomba;
        using (var enorme = Image.Black(8001, 8000)) bomba = enorme.PngsaveBuffer();
        Assert.Contains("64 milhões de pixels", await ErroAsync(await PostarAsync(_ana, bomba)));
        Assert.Contains("passa de 20 MB", await ErroAsync(await PostarAsync(_ana, new byte[ArquivoRotas.TamanhoMaximo + 1])));
        Assert.Contains("tipo:", await ErroAsync(await PostarAsync(_ana, Jpeg(), tipo: "impressao")));
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Arquivos.CountAsync()));
    }

    [Fact]
    public async Task CA100_recusa_no_envio_abaixo_de_200_dpi()
    {
        var boa = await EnviarFotoAsync(_ana, Jpeg(2000, 2000));
        var fraca = await EnviarFotoAsync(_ana, Jpeg(2000, 1999));

        var p = await RascunhoAsync(_ana, ItemCom(fraca.Id));
        Assert.Equal("itens[0].personalizacao.fundos.frente: A foto da frente do item 1 (A5) vai sair borrada: tem 199,9 dpi no tamanho impresso "
            + "e precisa de 200. Diminua o zoom ou use uma foto maior.", await ErroAsync(await PostarEnvioAsync(_ana, p)));
        // O zoom amplia a foto e baixa o dpi.
        var ampliada = await RascunhoAsync(_ana, ItemCom(boa.Id, 1.01m));
        Assert.Contains("198 dpi", await ErroAsync(await PostarEnvioAsync(_ana, ampliada)));

        var certa = await RascunhoAsync(_ana, ItemCom(boa.Id));
        Assert.Equal(new(boa.Id, 1m, 0m, 0m, true), certa.Itens[0].Personalizacao.Fundos!.Frente);
        var enviado = await LerAsync<PedidoResposta>(await PostarEnvioAsync(_ana, certa));
        Assert.Equal("enviado", enviado.Situacao);
        Assert.Equal([boa.Id], await VinculosAsync(certa.Id)); // o item congelado no envio leva o vínculo

        var devolvido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{certa.Id}/devolucao",
            new DevolucaoEntrada("Troque a cor.", enviado.Versao)));
        Assert.Equal(boa.Id, devolvido.Itens[0].Personalizacao.Fundos!.Frente!.ArquivoId);
        Assert.Equal([boa.Id, boa.Id], await VinculosAsync(certa.Id)); // a versão enviada e o novo rascunho
    }

    [Fact]
    public async Task Foto_do_balcao_fica_no_pedido_e_o_cliente_do_pedido_a_alcanca()
    {
        var daAna = await RascunhoAsync(_ana, _c.Item());
        var foto = await EnviarFotoAsync(_papeleiro);
        Assert.Equal(HttpStatusCode.NotFound, (await _ana.GetAsync($"{Arquivos}/{foto.Id}/link")).StatusCode);

        var gravado = await LerAsync<PedidoResposta>(await _papeleiro.PutAsJsonAsync($"{Rota}/{daAna.Id}/itens",
            new ItensEntrada([ItemCom(foto.Id)], daAna.Versao)));

        Assert.Equal(HttpStatusCode.OK, (await _ana.GetAsync($"{Arquivos}/{foto.Id}/link")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _bia.GetAsync($"{Arquivos}/{foto.Id}/link")).StatusCode);
        // O cliente grava de novo sem perder a foto que não foi ele que enviou.
        await LerAsync<PedidoResposta>(await _ana.PutAsJsonAsync($"{Rota}/{daAna.Id}/itens",
            new ItensEntrada([ItemCom(foto.Id, 1.5m) with { Id = gravado.Itens[0].Id }], gravado.Versao)));
        Assert.Equal([foto.Id], await VinculosAsync(daAna.Id));
    }

    [Fact]
    public async Task Fundo_exige_area_de_imagem_na_face_e_valores_validos()
    {
        var foto = await EnviarFotoAsync(_ana);
        var referencia = await EnviarFotoAsync(_ana, tipo: "referencia");
        Task<HttpResponseMessage> Criar(PersonalizacaoEntrada p) =>
            _ana.PostAsJsonAsync(Rota, new PedidoEntrada(Itens: [new(_c.Modelo, 1, [_c.Azul], p)]));

        Assert.Contains("não aceita foto de fundo no verso", await ErroAsync(await Criar(new(null, new(Verso: new(foto.Id))))));
        Assert.Contains("Foto não encontrada", await ErroAsync(await Criar(new(null, new(Frente: new(referencia.Id))))));
        Assert.Contains("o zoom não pode ser menor que 1", await ErroAsync(await Criar(new(null, new(Frente: new(foto.Id, 0.5m))))));
        Assert.Contains("A posição vai de -1 a 1", await ErroAsync(await Criar(new(null, new(Frente: new(foto.Id, X: 2m))))));
        Assert.Equal(HttpStatusCode.Created, (await Criar(new(null, new(Frente: new(foto.Id, 0.5m, Cobrir: false))))).StatusCode);
    }

    [Fact]
    public async Task Solicitacao_leva_imagens_de_referencia_proprias()
    {
        var p = await LerAsync<PedidoResposta>(await PostarEnvioAsync(_ana, await RascunhoAsync(_ana, _c.Item())));
        p = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/aceite", new AceiteEntrada(10, p.Versao)));
        var daBia = await EnviarFotoAsync(_bia, tipo: "referencia");
        var daAna = await EnviarFotoAsync(_ana, tipo: "referencia");
        Task<HttpResponseMessage> Solicitar(Guid arquivo) =>
            _ana.PostAsJsonAsync($"{Rota}/{p.Id}/solicitacoes", new SolicitacaoEntrada("Como na imagem.", p.Versao, [arquivo]));

        Assert.Equal("arquivos: Imagem não encontrada.", await ErroAsync(await Solicitar(daBia.Id)));
        var criada = await LerAsync<SolicitacaoResposta>(await Solicitar(daAna.Id), HttpStatusCode.Created);

        Assert.Equal([daAna.Id], criada.Arquivos);
        Assert.Equal(HttpStatusCode.NotFound, (await _bia.GetAsync($"{Arquivos}/{daAna.Id}/link")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _ana.GetAsync($"{Arquivos}/{daAna.Id}/link")).StatusCode);
    }
}
