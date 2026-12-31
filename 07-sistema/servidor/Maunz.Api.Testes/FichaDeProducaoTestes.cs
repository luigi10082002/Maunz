using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using NetVips;
using UglyToad.PdfPig;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>Ficha de produção em PDF (S9 P4, CA135), lida pelo texto do próprio PDF.</summary>
[Collection(BancoColecao.Nome)]
public sealed class FichaDeProducaoTestes(BancoFixture banco, MinioFixture minio) : IAsyncLifetime, IClassFixture<MinioFixture>
{
    private const string Rota = "/api/v1/pedidos";
    private ApiFactory _api = null!;
    private string _conexao = null!;
    private HttpClient _papeleiro = null!;
    private CenarioDePedido _c = null!;
    private Guid _cliente, _fonte, _miolo90, _wireoFino, _wireoGrosso;

    public async Task InitializeAsync()
    {
        _conexao = await banco.CriarBancoAsync();
        _api = new ApiFactory(_conexao, extra: minio.Configuracao(300));
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        _c = await CenarioDePedido.SemearAsync(_api);
        await _api.NoBancoAsync(async b =>
        {
            var cliente = new Cliente("Ana Souza", "ana@exemplo.com", null, null, null, null, DateTimeOffset.UtcNow);
            var fonte = new Fonte(Guid.NewGuid(), "Manuscrita Teste", "manuscrita.woff2", "OFL");
            var parteTexto = new Parte(Guid.NewGuid(), _c.Modelo, "texto", "Texto", PermissaoParte.Livre, false, 2);
            var area = new AreaPersonalizavel(Guid.NewGuid(), parteTexto.Id, FacePeca.Frente, TipoArea.Texto, 12m, 6m, 127m, 203m, true, false, 3, 60, 4m, 60m);
            var parteFoto = new Parte(Guid.NewGuid(), _c.Modelo, "capa", "Capa", PermissaoParte.Livre, false, 3);
            var imagem = new AreaPersonalizavel(Guid.NewGuid(), parteFoto.Id, FacePeca.Frente, TipoArea.Imagem, 0m, 0m, 145m, 215m, true, false, 1, null, null, null);
            var miolo = new Parte(Guid.NewGuid(), _c.Modelo, "miolo", "Miolo", PermissaoParte.Lista, false, 4);
            var m90 = new Opcao(Guid.NewGuid(), miolo.Id, "90 g", """{"folhaMm":0.11,"gramatura":90}""", 0m, false, true, 1);
            var wireo = new Parte(Guid.NewGuid(), _c.Modelo, "wireo", "Wire-o", PermissaoParte.Lista, false, 5);
            var fino = new Opcao(Guid.NewGuid(), wireo.Id, "5/8\"", """{"diametroMm":15.9}""", 0m, false, true, 1);
            var grosso = new Opcao(Guid.NewGuid(), wireo.Id, "1 1/8\"", """{"diametroMm":28.6}""", 0m, false, true, 2);
            var insumo = new Insumo("Elástico", UnidadeMedida.M, 0.8m, 0m, null, DateTimeOffset.UtcNow);
            var ficha = await b.Fichas.SingleAsync(f => f.ModeloId == _c.Modelo);
            b.AddRange(cliente, fonte, parteTexto, area, new AreaFonte(area.Id, fonte.Id), parteFoto, imagem, miolo, m90, wireo, fino, grosso, insumo,
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, insumo.Id, OrigemConsumo.Base, null, TipoConsumo.Formula, null, CorteElastico.Nome));
            await b.SaveChangesAsync();
            // Miolo padrão de 0,1 mm (CA01); a opção de 90 g troca para 0,11 mm (CA27).
            await b.Database.ExecuteSqlAsync($"UPDATE papel SET espessura_folha_mm = 0.1, nome = 'Sulfite 75 g'");
            (_cliente, _fonte, _miolo90, _wireoFino, _wireoGrosso) = (cliente.Id, fonte.Id, m90.Id, fino.Id, grosso.Id);
            return 0;
        });
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private TextoEntrada Texto(string conteudo) => new("texto-1", "texto", "frente", conteudo, _fonte.ToString(), 13m, new("#7c2340"), 0m,
        new("livre", 60m, 40m), new(60m, 18m));

    private async Task<PedidoResposta> PedidoAsync(ItemEntrada item)
    {
        var novo = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(_cliente)), HttpStatusCode.Created);
        return await LerAsync<PedidoResposta>(await _papeleiro.PutAsJsonAsync($"{Rota}/{novo.Id}/itens", new ItensEntrada([item], novo.Versao)));
    }

    private Task SituacaoAsync(Guid pedido, StatusPedido status) =>
        _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE pedido SET status = {status} WHERE id = {pedido}"));

    private async Task<PedidoResposta> FechadoAsync(ItemEntrada item)
    {
        var pedido = await PedidoAsync(item);
        await SituacaoAsync(pedido.Id, StatusPedido.SinalPago);
        return pedido;
    }

    private Task<HttpResponseMessage> FichaAsync(Guid pedido, HttpClient? quem = null) => (quem ?? _papeleiro).PostAsync($"{Rota}/{pedido}/ficha", null);

    /// <summary>O texto de todas as páginas, palavra a palavra, e quantas imagens há.</summary>
    private async Task<(string Texto, int Imagens)> LerFichaAsync(Guid pedido)
    {
        var resposta = await FichaAsync(pedido);
        Assert.True(resposta.StatusCode == HttpStatusCode.OK, $"{resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        Assert.Equal("application/pdf", resposta.Content.Headers.ContentType?.MediaType);
        using var pdf = PdfDocument.Open(await resposta.Content.ReadAsByteArrayAsync());
        var paginas = pdf.GetPages().ToList();
        return (string.Join(" ", paginas.SelectMany(p => p.GetWords()).Select(w => w.Text)), paginas.Sum(p => p.GetImages().Count()));
    }

    // CA01, CA27, CA29
    [Fact]
    public async Task ficha_contem_grossura_corte_wireo()
    {
        var fina = await FechadoAsync(_c.Item() with { Opcoes = [_c.Azul, _wireoGrosso], Personalizacao = new(null, Itens: [Texto("Ana Beatriz")]) });
        var (texto, _) = await LerFichaAsync(fina.Id);
        Assert.Contains("Grossura: 13,4 mm", texto);
        Assert.Contains("Wire-o: 1 1/8\"", texto);
        Assert.Contains("Adicionais: Elástico: Azul", texto);
        Assert.Contains("fonte Manuscrita Teste", texto);
        Assert.Contains("letra #7c2340", texto);
        Assert.Contains("x 60 mm, y 40 mm", texto);
        Assert.Contains("Capa 145 × 215 mm", texto);

        var grossa = await FechadoAsync(_c.Item() with { Opcoes = [_c.Azul, _miolo90, _wireoFino] });
        (texto, _) = await LerFichaAsync(grossa.Id);
        var corte = await _api.NoBancoAsync(b => b.Itens.Where(i => i.Opcoes.Any(o => o.OpcaoId == _miolo90)).Select(i => i.CorteElasticoMm!.Value).SingleAsync());
        Assert.Contains("Grossura: 14,36 mm", texto);
        Assert.InRange(corte, 273m, 275m);
        Assert.Contains($"Corte do elástico: {corte.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))} mm", texto);
        Assert.Contains("Wire-o: 5/8\"", texto);
        Assert.DoesNotContain("1 1/8", texto);
    }

    [Fact]
    public async Task ficha_cliente_403()
    {
        var pedido = await FechadoAsync(_c.Item());
        var cliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Ana", "ana@exemplo.com", "cliente"));

        Assert.Equal(HttpStatusCode.Forbidden, (await FichaAsync(pedido.Id, cliente)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await FichaAsync(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task ficha_nao_fechado_409()
    {
        var pedido = await PedidoAsync(_c.Item());
        StatusPedido[] comFicha = [StatusPedido.SinalPago, StatusPedido.EmProducao, StatusPedido.Pronto, StatusPedido.Entregue];

        foreach (var status in Enum.GetValues<StatusPedido>())
        {
            await SituacaoAsync(pedido.Id, status);
            Assert.Equal((status, comFicha.Contains(status) ? HttpStatusCode.OK : HttpStatusCode.Conflict), (status, (await FichaAsync(pedido.Id)).StatusCode));
        }
    }

    private async Task<(Guid Pedido, Guid Arquivo)> ComFotoAsync()
    {
        using var preta = Image.Black(1600, 2400, bands: 3);
        using var envio = new MultipartFormDataContent { { new ByteArrayContent(preta.JpegsaveBuffer()), "arquivo", "foto.jpg" } };
        var foto = await LerAsync<Maunz.Api.Modulos.Arquivos.Entrega.ArquivoResposta>(await _papeleiro.PostAsync("/api/v1/arquivos", envio), HttpStatusCode.Created);
        var pedido = await FechadoAsync(_c.Item() with { Personalizacao = new(null, new(new FundoEntrada(foto.Id))) });
        return (pedido.Id, foto.Id);
    }

    [Fact]
    public async Task ficha_com_foto_apagada_gera_sem_imagem()
    {
        var (pedido, arquivo) = await ComFotoAsync();
        var (texto, imagens) = await LerFichaAsync(pedido);
        Assert.Equal(1, imagens);
        Assert.DoesNotContain("Aviso", texto);

        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE arquivo SET excluido_em = now() WHERE id = {arquivo}"));

        (texto, imagens) = await LerFichaAsync(pedido);
        Assert.Equal(0, imagens);
        Assert.Contains("não está mais guardada", texto);
    }

    [Fact]
    public async Task ficha_sem_armazenamento_503()
    {
        var (pedido, _) = await ComFotoAsync();
        // Outro bucket, que não existe: a leitura falha no armazenamento.
        await using var semBucket = new ApiFactory(_conexao,
            extra: new(minio.Configuracao(300)) { ["Armazenamento:Bucket"] = "nao-existe" });
        var papeleiro = semBucket.CreateClient();
        papeleiro.DefaultRequestHeaders.Authorization = _papeleiro.DefaultRequestHeaders.Authorization;

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await FichaAsync(pedido, papeleiro)).StatusCode);
    }

    [Fact]
    public async Task texto_do_cliente_como_texto_puro()
    {
        const string marcacao = "<b>oi</b> **x** <svg/> {0}";
        var pedido = await FechadoAsync(_c.Item() with { Personalizacao = new("<script>a</script> [link](u)", Itens: [Texto(marcacao)]) });

        var (texto, _) = await LerFichaAsync(pedido.Id);

        Assert.Contains(marcacao, texto);
        Assert.Contains("<script>a</script> [link](u)", texto);
    }

    [Fact]
    public async Task versao_no_rodape()
    {
        var pedido = await FechadoAsync(_c.Item());

        var (texto, _) = await LerFichaAsync(pedido.Id);
        Assert.Contains($"Pedido nº {pedido.Numero} · versão 1 · página 1 de 1", texto);
    }
}
