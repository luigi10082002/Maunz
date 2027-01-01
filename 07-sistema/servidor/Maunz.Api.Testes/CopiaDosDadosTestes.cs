using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Arquivos.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Privacidade.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NetVips;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>Cópia dos dados do titular (S6 P2: CA112, RN76), com PostgreSQL e MinIO reais.</summary>
[Collection(BancoColecao.Nome)]
public sealed class CopiaDosDadosTestes(BancoFixture banco, MinioFixture minio) : IAsyncLifetime, IClassFixture<MinioFixture>
{
    private const string Meus = "/api/v1/eu/dados", Pedidos = "/api/v1/pedidos";

    private ApiFactory _api = null!;
    private CenarioDePedido _c = null!;
    private HttpClient _ana = null!, _bia = null!, _papeleiro = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync(), extra: minio.Configuracao(300));
        _c = await SemearAsync(_api);
        await _api.NoBancoAsync(async b =>
        {
            var parte = new Parte(Guid.NewGuid(), _c.Modelo, "fundo", "Foto de fundo", PermissaoParte.Livre, false, 2);
            b.AddRange(parte, new AreaPersonalizavel(Guid.NewGuid(), parte.Id, FacePeca.Frente, TipoArea.Imagem, 0m, 0m, 254m, 254m, true, false, 1, null, null, null));
            return await b.SaveChangesAsync();
        });
        _ana = _api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Ana", "ana@exemplo.com"));
        _bia = _api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Bia", "bia@exemplo.com"));
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    [Fact]
    public async Task Lista_so_os_meus_pedidos_de_dados()
    {
        var meu = await PedirAsync(_ana);
        await PedirAsync(_bia);

        var lista = await _ana.GetFromJsonAsync<PedidoDeDadosResposta[]>(Meus);

        Assert.Equal([meu.Id], lista!.Select(p => p.Id));
        var semConfirmar = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Caio", "caio@exemplo.com", "cliente"));
        Assert.Equal(HttpStatusCode.Forbidden, (await semConfirmar.GetAsync(Meus)).StatusCode);
    }

    private static async Task<Guid> FotoAsync(HttpClient quem)
    {
        using var preta = Image.Black(40, 30, bands: 3);
        var arquivo = new ByteArrayContent(preta.JpegsaveBuffer());
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return (await LerAsync<ArquivoResposta>(await quem.PostAsync("/api/v1/arquivos", new MultipartFormDataContent { { arquivo, "arquivo", "f.jpg" } }),
            HttpStatusCode.Created)).Id;
    }

    /// <summary>Pedido com foto de fundo e um comentário.</summary>
    private async Task<Guid> PedidoAsync(HttpClient quem, string texto)
    {
        var foto = await FotoAsync(quem);
        var pedido = await LerAsync<PedidoResposta>(await quem.PostAsJsonAsync(Pedidos,
            new PedidoEntrada(Itens: [new(_c.Modelo, 1, [_c.Azul], new(texto, new(Frente: new(foto))))])), HttpStatusCode.Created);
        var comentario = await quem.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/comentarios", new ComentarioEntrada("Comentário de " + texto));
        Assert.True(comentario.IsSuccessStatusCode, await comentario.Content.ReadAsStringAsync());
        return foto;
    }

    private static async Task<PedidoDeDadosResposta> PedirAsync(HttpClient quem) =>
        await LerAsync<PedidoDeDadosResposta>(await quem.PostAsJsonAsync(Meus, new PedidoDeDadosEntrada("copia")), HttpStatusCode.Created);

    private static async Task<(string Dados, string[] Fotos)> ZipAsync(HttpResponseMessage resposta)
    {
        Assert.True(resposta.StatusCode == HttpStatusCode.OK, $"{resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        Assert.Equal("application/zip", resposta.Content.Headers.ContentType!.MediaType);
        using var zip = new ZipArchive(new MemoryStream(await resposta.Content.ReadAsByteArrayAsync()));
        using var leitor = new StreamReader(zip.GetEntry("dados.json")!.Open(), Encoding.UTF8);
        var fotos = zip.Entries.Where(e => e.FullName.StartsWith("fotos/")).ToArray();
        Assert.All(fotos, f => Assert.True(f.Length > 0));
        return (await leitor.ReadToEndAsync(), fotos.Select(f => f.FullName).ToArray());
    }

    private async Task<(string Dados, string[] Fotos)> MinhaCopiaAsync() =>
        await ZipAsync(await _ana.GetAsync($"{Meus}/{(await PedirAsync(_ana)).Id}/copia"));

    [Fact]
    public async Task copia_contem_so_o_titular()
    {
        var minha = await PedidoAsync(_ana, "texto da Ana");
        var alheia = await PedidoAsync(_bia, "texto da Bia");

        var (dados, fotos) = await MinhaCopiaAsync();

        Assert.Equal([$"fotos/{minha}.jpg"], fotos);
        Assert.Contains("ana@exemplo.com", dados);
        Assert.Contains("texto da Ana", dados);
        Assert.Contains("Comentário de texto da Ana", dados);
        Assert.DoesNotContain("Bia", dados);
        Assert.DoesNotContain("bia@exemplo.com", dados);
        Assert.DoesNotContain(alheia.ToString(), dados);
        // Duas linhas: o pedido criado e o download.
        Assert.Equal(2, await _api.NoBancoAsync(b => b.Auditorias.CountAsync(a => a.Tabela == "pedido_titular")));
    }

    [Fact]
    public async Task download_repetido_fica_no_rastro_sem_dado_pessoal()
    {
        var pedido = await PedirAsync(_ana);

        await ZipAsync(await _ana.GetAsync($"{Meus}/{pedido.Id}/copia"));
        await ZipAsync(await _ana.GetAsync($"{Meus}/{pedido.Id}/copia"));

        var rastro = await _api.NoBancoAsync(b => b.Auditorias.AsNoTracking()
            .Where(a => a.RegistroId == pedido.Id && a.Alteracoes != null).ToListAsync());
        Assert.Equal(2, rastro.Count);
        Assert.All(rastro, a =>
        {
            Assert.Contains("copia_baixada", a.Alteracoes);
            Assert.DoesNotContain("ana", a.Alteracoes, StringComparison.OrdinalIgnoreCase);
            Assert.NotNull(a.UsuarioId);
        });
    }

    [Fact]
    public async Task copia_sem_foto_de_outro_cliente()
    {
        var minha = await PedidoAsync(_ana, "texto da Ana");
        var alheia = await PedidoAsync(_bia, "texto da Bia");
        // Como se a conta da Ana, também da equipe, tivesse enviado a foto do pedido da Bia.
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(
            $"UPDATE arquivo SET usuario_id = (SELECT usuario_id FROM arquivo WHERE id = {minha}) WHERE id = {alheia}"));

        var (dados, fotos) = await MinhaCopiaAsync();

        Assert.Equal([$"fotos/{minha}.jpg"], fotos);
        Assert.DoesNotContain(alheia.ToString(), dados);
    }

    [Fact]
    public async Task comentario_da_papelaria_e_financeiro_entram()
    {
        await PedidoAsync(_ana, "texto da Ana");
        var pedido = await _api.NoBancoAsync(b => b.Pedidos.Select(p => p.Id).SingleAsync());
        var resposta = await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido}/comentarios", new ComentarioEntrada("recado da loja"));
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        await _api.NoBancoAsync(async b =>
        {
            var agora = DateTimeOffset.UtcNow;
            var hoje = DateOnly.FromDateTime(agora.UtcDateTime);
            var conta = new ContaReceber(pedido, TipoCobranca.Sinal, 40m, null, null, agora);
            b.Add(conta);
            await b.SaveChangesAsync();
            b.AddRange(new Recebimento(conta.Id, 40m, FormaRecebimento.Pix, 1, hoje, "chave-r", null, agora),
                new Devolucao(pedido, 25m, FormaRecebimento.Pix, hoje, CausaDevolucao.DesistenciaDepoisCompra, 15m, "desistiu", "chave-d", null, agora));
            return await b.SaveChangesAsync();
        });

        var dados = (await MinhaCopiaAsync()).Dados;

        using var json = JsonDocument.Parse(dados);
        var p = json.RootElement.GetProperty("pedidos")[0];
        Assert.Contains(p.GetProperty("comentarios").EnumerateArray(),
            c => c.GetProperty("texto").GetString() == "recado da loja" && c.GetProperty("autor").GetString() == "papelaria");
        Assert.DoesNotContain("Beto", dados);
        Assert.Equal(40m, p.GetProperty("cobrancas")[0].GetProperty("recebimentos")[0].GetProperty("valor").GetDecimal());
        Assert.Equal(15m, p.GetProperty("devolucoes")[0].GetProperty("custoRetido").GetDecimal());
    }

    [Fact]
    public async Task foto_ausente_no_armazenamento_nao_quebra_a_copia()
    {
        var foto = await PedidoAsync(_ana, "texto da Ana");
        var chave = await _api.NoBancoAsync(b => b.Arquivos.Where(a => a.Id == foto).Select(a => a.Chave).SingleAsync());
        await _api.Services.GetRequiredService<Armazenamento>().ApagarAsync(Arquivo.ChaveDeImpressao(chave), default);

        var (dados, fotos) = await MinhaCopiaAsync();

        Assert.Empty(fotos);
        Assert.DoesNotContain($"fotos/{foto}", dados);
    }

    [Fact]
    public async Task outro_404()
    {
        var meu = await PedirAsync(_ana);
        await PedirAsync(_bia); // cria o cadastro dela

        Assert.Equal(HttpStatusCode.NotFound, (await _bia.GetAsync($"{Meus}/{meu.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _bia.GetAsync($"{Meus}/{meu.Id}/copia")).StatusCode);
        Assert.Equal(meu.Id, (await LerAsync<PedidoDeDadosResposta>(await _ana.GetAsync($"{Meus}/{meu.Id}"))).Id);
    }

    [Fact]
    public async Task sem_observacao_interna()
    {
        await PedirAsync(_ana);
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE cliente SET observacao = 'anotacao-interna' WHERE email = 'ana@exemplo.com'"));

        Assert.DoesNotContain("anotacao-interna", (await MinhaCopiaAsync()).Dados);
    }

    [Fact]
    public async Task foto_excluida_fica_fora()
    {
        var foto = await PedidoAsync(_ana, "texto da Ana");
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE arquivo SET excluido_em = now() WHERE id = {foto}"));

        var (dados, fotos) = await MinhaCopiaAsync();

        Assert.Empty(fotos);
        Assert.DoesNotContain($"fotos/{foto}", dados);
    }

    [Fact]
    public async Task papeleiro_gera_de_cliente_sem_conta()
    {
        var cliente = new Cliente("Caio", null, "11999990000", null, "anotacao-interna", null, DateTimeOffset.UtcNow);
        await _api.NoBancoAsync(async b =>
        {
            b.Add(cliente);
            return await b.SaveChangesAsync();
        });

        var (dados, fotos) = await ZipAsync(await _papeleiro.PostAsync($"/api/v1/clientes/{cliente.Id}/copia", null));

        Assert.Contains("Caio", dados);
        Assert.DoesNotContain("anotacao-interna", dados);
        Assert.DoesNotContain("Beto", dados);
        Assert.Empty(fotos);
        Assert.Equal(HttpStatusCode.NotFound, (await _papeleiro.PostAsync($"/api/v1/clientes/{Guid.NewGuid()}/copia", null)).StatusCode);
    }

    [Fact]
    public async Task acesso_negado_e_tipo_invalido()
    {
        var naoConfirmado = _api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Duda", "duda@exemplo.com", confirmado: false));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().PostAsJsonAsync(Meus, new PedidoDeDadosEntrada("copia"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await naoConfirmado.PostAsJsonAsync(Meus, new PedidoDeDadosEntrada("copia"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _papeleiro.PostAsJsonAsync(Meus, new PedidoDeDadosEntrada("copia"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _ana.PostAsync($"/api/v1/clientes/{Guid.NewGuid()}/copia", null)).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _ana.PostAsJsonAsync(Meus, new PedidoDeDadosEntrada("outro"))).StatusCode);
    }
}
