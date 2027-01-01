using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>Textos da capa guardados no pedido (S9 P1).</summary>
[Collection(BancoColecao.Nome)]
public sealed class TextosDaCapaTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/pedidos";
    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!;
    private CenarioDePedido _c = null!;
    private Guid _cliente, _fonte;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        _c = await CenarioDePedido.SemearAsync(_api);
        (_cliente, _fonte) = await _api.NoBancoAsync(async b =>
        {
            var cliente = new Cliente("Ana Souza", "ana@exemplo.com", null, null, null, null, DateTimeOffset.UtcNow);
            var fonte = new Fonte(Guid.NewGuid(), "manuscrita", "manuscrita.woff2", "OFL");
            b.AddRange(cliente, fonte);
            var ordem = 2;
            foreach (var face in new[] { FacePeca.Frente, FacePeca.Verso })
            {
                var parte = new Parte(Guid.NewGuid(), _c.Modelo, $"texto_{ordem}", "Texto", PermissaoParte.Livre, false, (short)ordem++);
                var area = new AreaPersonalizavel(Guid.NewGuid(), parte.Id, face, TipoArea.Texto, face == FacePeca.Frente ? 12m : 6m, 6m, 127m, 203m,
                    true, false, 2, 20, 4m, 60m);
                b.AddRange(parte, area, new AreaFonte(area.Id, fonte.Id));
            }
            await b.SaveChangesAsync();
            return (cliente.Id, fonte.Id);
        });
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private TextoEntrada Texto(string conteudo = "Ana Beatriz", decimal x = 71m, decimal y = 152m, string? fonte = null) =>
        new("texto-1", "texto", "frente", conteudo, fonte ?? _fonte.ToString(), 13m, new(null, "#fffdf8"), 0m, new("livre", x, y), new(60m, 18m),
            new(Negrito: true), "centro", new(0m, 1.2m), "contorno", 0.8m);

    private ItemEntrada Item(params TextoEntrada[] textos) => _c.Item() with { Personalizacao = new(null, Itens: [.. textos]) };

    private async Task<PedidoResposta> NovoAsync() =>
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(_cliente)), HttpStatusCode.Created);

    private Task<HttpResponseMessage> GravarAsync(PedidoResposta p, ItemEntrada item) =>
        _papeleiro.PutAsJsonAsync($"{Rota}/{p.Id}/itens", new ItensEntrada([item], p.Versao));

    private async Task<PedidoResposta> ComTextoAsync() => await LerAsync<PedidoResposta>(await GravarAsync(await NovoAsync(), Item(Texto())));

    private async Task<PedidoResposta> ObterAsync(Guid id) => await LerAsync<PedidoResposta>(await _papeleiro.GetAsync($"{Rota}/{id}"));

    private static IReadOnlyList<TextoEntrada>? Textos(PedidoResposta p) => Assert.Single(p.Itens).Personalizacao.Itens;

    private async Task RecusaAsync(string campo, params TextoEntrada[] textos)
    {
        var resposta = await GravarAsync(await NovoAsync(), Item(textos));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        Assert.Equal([campo], doc.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name));
    }

    // CA89
    [Fact]
    public async Task textos_salvos_voltam_iguais()
    {
        TextoEntrada[] textos = [Texto(), Texto("Diário\nde viagem", y: 40m) with { Id = "texto-2", Posicao = new("grade", Coluna: 1, Linha: 0), Giro = -12m }];
        var pedido = await LerAsync<PedidoResposta>(await GravarAsync(await NovoAsync(), Item(textos)));

        Assert.Equal(textos, Textos(await ObterAsync(pedido.Id)));
    }

    // CA89
    [Fact]
    public async Task sem_textos_no_put_mantem()
    {
        var pedido = await ComTextoAsync();
        var id = pedido.Itens[0].Id;

        var mantido = await LerAsync<PedidoResposta>(await GravarAsync(pedido, _c.Item(2) with { Id = id }));
        Assert.Equal([Texto()], Textos(mantido));

        var apagado = await LerAsync<PedidoResposta>(await GravarAsync(mantido, Item() with { Id = mantido.Itens[0].Id }));
        Assert.Null(Textos(apagado));
    }

    // CA24
    [Fact]
    public Task limite_por_face_422() => RecusaAsync("itens[0].personalizacao.itens[2]", Texto(y: 40m), Texto(y: 90m), Texto(y: 150m));

    // CA03
    [Fact]
    public Task fora_da_area_segura_422() => RecusaAsync("itens[0].personalizacao.itens[1].posicao", Texto(), Texto(x: 120m, y: 40m));

    // A posição automática que a tela resolveu vai para a ficha: também é conferida.
    [Fact]
    public Task automatica_fora_da_area_422() =>
        RecusaAsync("itens[0].personalizacao.itens[0].posicao", Texto() with { Posicao = new("auto", XMm: 140m, YMm: 40m) });

    [Fact]
    public Task fonte_nao_permitida_422() => RecusaAsync("itens[0].personalizacao.itens[0].fonte", Texto(fonte: Guid.NewGuid().ToString()));

    [Fact]
    public Task caracteres_acima_422() => RecusaAsync("itens[0].personalizacao.itens[0].conteudo", Texto(new string('a', 21)));

    [Fact]
    public async Task texto_vazio_descartado()
    {
        var pedido = await LerAsync<PedidoResposta>(await GravarAsync(await NovoAsync(), Item(Texto("  ", fonte: "outra"), Texto())));

        Assert.Equal([Texto()], Textos(pedido));
    }

    /// <summary>A ficha passa a consumir elástico em toda peça.</summary>
    private Task ComElasticoAsync() => _api.NoBancoAsync(async b =>
    {
        var insumo = new Insumo("Elástico", UnidadeMedida.M, 0.8m, 0m, null, DateTimeOffset.UtcNow);
        var ficha = await b.Fichas.SingleAsync(f => f.ModeloId == _c.Modelo);
        b.AddRange(insumo, new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, insumo.Id, OrigemConsumo.Base, null, TipoConsumo.Formula, null, CorteElastico.Nome));
        return await b.SaveChangesAsync();
    });

    // A faixa de 21 mm do elástico: borda direita na frente, esquerda no verso.
    [Theory]
    [InlineData("frente", 100)]
    [InlineData("verso", 45)]
    public async Task faixa_do_elastico_422(string face, int x)
    {
        var texto = Texto(x: x) with { Face = face };
        await LerAsync<PedidoResposta>(await GravarAsync(await NovoAsync(), Item(texto)));

        await ComElasticoAsync();

        await RecusaAsync("itens[0].personalizacao.itens[0].posicao", texto);
    }

    [Fact]
    public async Task cor_fora_da_paleta_so_com_cor_livre()
    {
        var daPaleta = Texto() with { Cores = new("#7c2340", "#1d1d20") };
        var outra = Texto() with { Cores = new("#123456", null) };
        await LerAsync<PedidoResposta>(await GravarAsync(await NovoAsync(), Item(daPaleta)));
        await RecusaAsync("itens[0].personalizacao.itens[0].cores.letra", outra);

        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE area_personalizavel SET cor_livre = true"));

        await LerAsync<PedidoResposta>(await GravarAsync(await NovoAsync(), Item(outra)));
        await RecusaAsync("itens[0].personalizacao.itens[0].cores.letra", Texto() with { Cores = new("azul", null) });
    }

    [Fact]
    public async Task sem_posicao_livre_so_as_prontas()
    {
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE area_personalizavel SET posicao_livre = false"));

        await RecusaAsync("itens[0].personalizacao.itens[0].posicao", Texto());
        await LerAsync<PedidoResposta>(await GravarAsync(await NovoAsync(), Item(Texto() with { Posicao = new("auto") })));
    }

    private async Task<PedidoResposta> FechadoAsync()
    {
        var pedido = await ComTextoAsync();
        var enviado = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/envio",
            new EnvioEntrada(true, pedido.Total, pedido.Versao)));
        return await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/aceite", new AceiteEntrada(15, enviado.Versao)));
    }

    [Fact]
    public async Task versao_aceita_imutavel()
    {
        var pedido = await FechadoAsync();

        Assert.Equal(HttpStatusCode.Conflict, (await GravarAsync(pedido, Item(Texto("Outro")))).StatusCode);
        Assert.Equal([Texto()], Textos(await ObterAsync(pedido.Id)));
    }

    [Fact]
    public async Task alteracao_repete_textos()
    {
        var pedido = await FechadoAsync();
        var antes = await _api.NoBancoAsync(async b => (await b.Pedidos.AsNoTracking().SingleAsync(p => p.Id == pedido.Id)).VersaoVigenteId);
        var solicitacao = await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/solicitacoes",
            new SolicitacaoEntrada("Trocar a entrega.", pedido.Versao)), HttpStatusCode.Created);
        var proposta = await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{solicitacao.Id}/resposta",
            new RespostaEntrada("aceitar", NovoTotal: pedido.Total + 10m, Versao: solicitacao.VersaoPedido)));
        await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{solicitacao.Id}/confirmacao",
            new ConfirmacaoEntrada(true, proposta.VersaoPedido)));

        var depois = await _api.NoBancoAsync(async b => (await b.Pedidos.AsNoTracking().SingleAsync(p => p.Id == pedido.Id)).VersaoVigenteId);
        Assert.NotEqual(antes, depois);
        Assert.Equal([Texto()], Textos(await ObterAsync(pedido.Id)));
    }
}
