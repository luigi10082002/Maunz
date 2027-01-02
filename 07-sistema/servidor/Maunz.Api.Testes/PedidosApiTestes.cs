using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>Rotas do pedido lançado pelo papeleiro (S4 P2).</summary>
public sealed class PedidosApiTestes(BancoFixture banco) : IAsyncLifetime, IClassFixture<BancoFixture>
{
    private const string Rota = "/api/v1/pedidos";
    private static readonly DateTimeOffset Agora = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!;
    private Guid _cliente, _modelo, _rascunho, _azul, _preto, _inativa;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        await _api.NoBancoAsync(async b =>
        {
            var cliente = new Cliente("Ana Souza", "ana@exemplo.com", null, null, null, null, Agora);
            var papel = new Papel(Guid.NewGuid(), "Sulfite 90 g", 90, 0.11m);
            var medidas = new MedidasModelo(145m, 215m, 140m, 210m, 96, 1.9m, 16, 8m, 2.5m, 20m, 3m, 190m, 10m);
            var modelo = new Modelo(papel.Id, "A5", null, "caderno", "wire-o", medidas, 49.9m, 7, null, Agora);
            modelo.Atualizar(papel.Id, "A5", null, "caderno", "wire-o", medidas, 49.9m, 7, true, Agora);
            var rascunho = new Modelo(papel.Id, "Em estudo", null, "caderno", "wire-o", medidas, 10m, 7, null, Agora);
            var parte = new Parte(Guid.NewGuid(), modelo.Id, "elastico", "Elástico", PermissaoParte.Lista, true, 1);
            var preto = new Opcao(Guid.NewGuid(), parte.Id, "Preto", "{}", 0m, true, true, 1);
            var azul = new Opcao(Guid.NewGuid(), parte.Id, "Azul", "{}", 6m, false, true, 2);
            var inativa = new Opcao(Guid.NewGuid(), parte.Id, "Verde", "{}", 0m, false, false, 3);
            b.AddRange(cliente, papel, modelo, rascunho, parte, preto, azul, inativa);
            await b.SaveChangesAsync();
            (_cliente, _modelo, _rascunho, _azul, _preto, _inativa) = (cliente.Id, modelo.Id, rascunho.Id, azul.Id, preto.Id, inativa.Id);
            return true;
        });
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private async Task<PedidoResposta> CriarAsync()
    {
        var resposta = await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(_cliente));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var pedido = (await resposta.Content.ReadFromJsonAsync<PedidoResposta>())!;
        Assert.Equal($"{Rota}/{pedido.Id}", resposta.Headers.Location!.OriginalString);
        return pedido;
    }

    private Task<HttpResponseMessage> GravarAsync(PedidoResposta p, params ItemEntrada[] itens) =>
        _papeleiro.PutAsJsonAsync($"{Rota}/{p.Id}/itens", new ItensEntrada([.. itens], p.Versao));

    private ItemEntrada Item(int quantidade, Guid opcao, string? diferente = null) => new(_modelo, quantidade, [opcao], new(diferente));

    private static async Task<string[]> CamposComErroAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return [.. doc.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name)];
    }

    [Fact]
    public async Task Cria_rascunho_com_numero_versao_1_e_historico_e_aparece_na_busca()
    {
        var primeiro = await CriarAsync();
        var segundo = await CriarAsync();

        Assert.Equal(("rascunho", "balcao", "Ana Souza", 0m), (primeiro.Situacao, primeiro.Canal, primeiro.Cliente, primeiro.Total));
        Assert.Equal(primeiro.Numero + 1, segundo.Numero);
        await _api.NoBancoAsync(async b =>
        {
            Assert.Equal(1, (await b.PedidoVersoes.SingleAsync(v => v.PedidoId == primeiro.Id)).Numero);
            var linha = await b.Historicos.SingleAsync(h => h.PedidoId == primeiro.Id);
            Assert.Equal((null, StatusPedido.Rascunho), (linha.De, linha.Para));
            Assert.NotNull(linha.UsuarioId);
            return true;
        });
        async Task<int[]> Buscar(string q) => [.. (await _papeleiro.GetFromJsonAsync<ListaPaginada<PedidoResumo>>($"{Rota}?q={q}"))!.Itens.Select(i => i.Numero)];
        Assert.Equal([segundo.Numero, primeiro.Numero], await Buscar("souza"));
        Assert.Equal([segundo.Numero], await Buscar($"{segundo.Numero}"));
        Assert.Empty(await Buscar("ninguem"));
    }

    [Fact]
    public async Task Cliente_ausente_ou_desconhecido_devolve_422()
    {
        Assert.Contains("clienteId", await CamposComErroAsync(await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(null))));
        Assert.Contains("clienteId", await CamposComErroAsync(await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(Guid.NewGuid()))));
    }

    // CA84
    [Fact]
    public async Task Preco_enviado_e_ignorado()
    {
        var pedido = await CriarAsync();

        var resposta = await _papeleiro.PutAsJsonAsync($"{Rota}/{pedido.Id}/itens", new
        {
            versao = pedido.Versao,
            total = 1m,
            itens = new[] { new { modeloId = _modelo, quantidade = 2, opcoes = new[] { _azul }, precoUnitario = 0.01m, preco = 0.01m } },
        });

        var gravado = (await resposta.Content.ReadFromJsonAsync<PedidoResposta>())!;
        Assert.Equal((111.8m, 55.9m), (gravado.Total, Assert.Single(gravado.Itens).PrecoUnitario));
    }

    // CA85
    [Fact]
    public async Task Rascunho_com_dois_itens_reaberto_volta_igual()
    {
        var pedido = await CriarAsync();
        var gravado = await GravarAsync(pedido, Item(1, _azul, " Capa com nome "), Item(3, _preto));
        Assert.Equal(HttpStatusCode.OK, gravado.StatusCode);

        var reaberto = (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{pedido.Id}"))!;

        Assert.Equal(55.9m + 3 * 49.9m, reaberto.Total);
        Assert.Equal([(1, _azul, "Azul", "Capa com nome"), (3, _preto, "Preto", null)],
            reaberto.Itens.Select(i => (i.Quantidade, i.Opcoes[0].OpcaoId, i.Opcoes[0].Nome, i.Personalizacao.QueroAlgoDiferente)));
        Assert.All(reaberto.Itens, i => Assert.Equal("A5", i.Modelo));
        // Trocar os itens substitui todos, sem deixar os antigos no banco.
        var menor = await GravarAsync(reaberto, Item(1, _preto));
        Assert.Equal(49.9m, (await menor.Content.ReadFromJsonAsync<PedidoResposta>())!.Total);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Itens.CountAsync()));
    }

    [Fact]
    public async Task Modelo_nao_publicado_opcao_inativa_ou_quantidade_zero_devolvem_422_sem_gravar()
    {
        var pedido = await CriarAsync();

        Assert.Contains("itens[0].modeloId", await CamposComErroAsync(await GravarAsync(pedido, new ItemEntrada(_rascunho, 1, []))));
        Assert.Contains("itens[1].opcoes", await CamposComErroAsync(await GravarAsync(pedido, Item(1, _azul), Item(1, _inativa))));
        Assert.Contains("itens[0].quantidade", await CamposComErroAsync(await GravarAsync(pedido, Item(0, _azul))));
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Itens.CountAsync()));
        Assert.Equal(pedido.Versao, (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{pedido.Id}"))!.Versao);
    }

    [Fact]
    public async Task Versao_velha_devolve_409()
    {
        var pedido = await CriarAsync();
        Assert.Equal(HttpStatusCode.OK, (await GravarAsync(pedido, Item(1, _azul))).StatusCode);

        Assert.Equal(HttpStatusCode.Conflict, (await GravarAsync(pedido, Item(2, _azul))).StatusCode);
    }

    private Task<PedidoResposta?> LerAsync(Guid id) => _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{id}");

    // BUG28 / CA257: o enviado guarda a aparência do envio; o rascunho segue o catálogo. Lido como JSON para compilar sem os campos.
    [Fact]
    public async Task previa_usa_a_copia_da_versao()
    {
        const string antiga = """{"cor":"#1f4e9c"}""", nova = """{"cor":"#c0392b"}""";
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE opcao SET valor = {antiga}::jsonb WHERE id = {_azul}"));
        async Task<PedidoResposta> ComItemAsync() =>
            (await (await GravarAsync(await CriarAsync(), Item(1, _azul))).Content.ReadFromJsonAsync<PedidoResposta>())!;
        var (rascunho, paraEnviar) = (await ComItemAsync(), await ComItemAsync());
        var envio = await _papeleiro.PostAsJsonAsync($"{Rota}/{paraEnviar.Id}/envio", new EnvioEntrada(true, paraEnviar.Total, paraEnviar.Versao));
        Assert.Equal(HttpStatusCode.OK, envio.StatusCode);

        await _api.NoBancoAsync(async b =>
        {
            await b.Database.ExecuteSqlAsync($"UPDATE opcao SET valor = {nova}::jsonb WHERE id = {_azul}");
            await b.Database.ExecuteSqlAsync($"UPDATE modelo SET altura_capa_mm = 230 WHERE id = {_modelo}");
            return await b.Database.ExecuteSqlAsync($"UPDATE papel SET espessura_folha_mm = 0.2");
        });

        async Task<(string? Cor, decimal? Altura, decimal? Folha)> AparenciaAsync(Guid id)
        {
            using var doc = JsonDocument.Parse(await _papeleiro.GetStringAsync($"{Rota}/{id}"));
            var item = doc.RootElement.GetProperty("itens")[0];
            static JsonElement? Campo(JsonElement? e, string nome) =>
                e is { ValueKind: JsonValueKind.Object } o && o.TryGetProperty(nome, out var v) ? v : null;
            return (Campo(Campo(item.GetProperty("opcoes")[0], "valor"), "cor")?.GetString(),
                Campo(Campo(item, "medidas"), "alturaCapaMm")?.GetDecimal(),
                Campo(item, "espessuraFolhaMm")?.GetDecimal());
        }

        Assert.Equal(("#1f4e9c", 215m, 0.11m), await AparenciaAsync(paraEnviar.Id));
        Assert.Equal(("#c0392b", 230m, 0.2m), await AparenciaAsync(rascunho.Id));
    }

    // BUG28: opção de código próprio aceita qualquer JSON, e a cópia no item é fiel.
    [Fact]
    public async Task envio_copia_valor_que_nao_e_objeto()
    {
        var parte = new Parte(Guid.NewGuid(), _modelo, "acabamento-da-casa", "Acabamento da casa", PermissaoParte.Lista, false, 2);
        var opcao = new Opcao(Guid.NewGuid(), parte.Id, "Dourado", "\"dourado\"", 0m, false, true, 1);
        await _api.NoBancoAsync(async b => { b.AddRange(parte, opcao); return await b.SaveChangesAsync(); });

        var criado = await CriarAsync();
        var gravacao = await GravarAsync(criado, new ItemEntrada(_modelo, 1, [_azul, opcao.Id], new(null)));
        Assert.True(gravacao.IsSuccessStatusCode, $"gravar: {(int)gravacao.StatusCode} {await gravacao.Content.ReadAsStringAsync()}");
        var gravado = (await gravacao.Content.ReadFromJsonAsync<PedidoResposta>())!;
        var envio = await _papeleiro.PostAsJsonAsync($"{Rota}/{gravado.Id}/envio", new EnvioEntrada(true, gravado.Total, gravado.Versao));
        Assert.True(envio.IsSuccessStatusCode, $"enviar: {(int)envio.StatusCode} {await envio.Content.ReadAsStringAsync()}");

        using var doc = JsonDocument.Parse(await _papeleiro.GetStringAsync($"{Rota}/{gravado.Id}"));
        var lida = doc.RootElement.GetProperty("itens")[0].GetProperty("opcoes").EnumerateArray()
            .Single(o => o.GetProperty("opcaoId").GetGuid() == opcao.Id);
        Assert.Equal("dourado", lida.GetProperty("valor").GetString());
    }

    private static ItemEntrada Repetido(ItemResposta i) => new(i.ModeloId, i.Quantidade, [.. i.Opcoes.Where(o => !o.Fixa).Select(o => o.OpcaoId)], i.Personalizacao, i.Id);

    [Fact]
    public async Task Modelo_despublicado_marca_os_itens_tira_do_total_e_ainda_deixa_remover_um()
    {
        var pedido = await CriarAsync();
        await GravarAsync(pedido, Item(1, _azul), Item(3, _preto));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE modelo SET publicado = false WHERE id = {_modelo}"));

        var lido = (await LerAsync(pedido.Id))!;

        Assert.Equal(0m, lido.Total);
        Assert.All(lido.Itens, i => Assert.Equal((false, "Este modelo saiu do catálogo.", "A5"), (i.ModeloDisponivel, i.Motivo, i.Modelo)));
        Assert.Equal(0m, Assert.Single((await _papeleiro.GetFromJsonAsync<ListaPaginada<PedidoResumo>>(Rota))!.Itens).Total);
        var menor = await GravarAsync(lido, Repetido(lido.Itens[1]));
        Assert.Equal(HttpStatusCode.OK, menor.StatusCode);
        Assert.Equal(3, Assert.Single((await menor.Content.ReadFromJsonAsync<PedidoResposta>())!.Itens).Quantidade);
        // Mudar o item que não vale é recusado.
        var atual = (await LerAsync(pedido.Id))!;
        Assert.Contains("itens[0].modeloId", await CamposComErroAsync(await GravarAsync(atual, Repetido(atual.Itens[0]) with { Quantidade = 5 })));
    }

    [Fact]
    public async Task Opcao_desativada_marca_o_item_e_trocar_a_opcao_resolve_e_o_preco_segue_o_catalogo()
    {
        var pedido = await CriarAsync();
        await GravarAsync(pedido, Item(1, _azul), Item(2, _preto));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE opcao SET ativo = false, padrao = false WHERE id = {_azul}"));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE modelo SET preco_base = 60 WHERE id = {_modelo}"));

        var lido = (await LerAsync(pedido.Id))!;

        Assert.Equal("A opção Azul foi desativada na parte Elástico.", lido.Itens[0].Motivo);
        Assert.True(lido.Itens[0].ModeloDisponivel);
        Assert.Equal((null, 60m, 120m), (lido.Itens[1].Motivo, lido.Itens[1].PrecoUnitario, lido.Total));
        var trocado = await GravarAsync(lido, Repetido(lido.Itens[0]) with { Opcoes = [_preto] }, Repetido(lido.Itens[1]));
        var resposta = (await trocado.Content.ReadFromJsonAsync<PedidoResposta>())!;
        Assert.All(resposta.Itens, i => Assert.Null(i.Motivo));
        Assert.Equal(180m, resposta.Total);
    }

    [Theory]
    [InlineData("estoque")]
    [InlineData("financeiro")]
    public async Task Quem_nao_e_papeleiro_recebe_403(string papel)
    {
        var outro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Caio", "caio@exemplo.com", papel));

        Assert.Equal(HttpStatusCode.Forbidden, (await outro.GetAsync(Rota)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await outro.PostAsJsonAsync(Rota, new PedidoEntrada(_cliente))).StatusCode);
    }

    [Fact]
    public async Task Apagar_rascunho_devolve_204_de_novo_tambem_e_fica_na_auditoria()
    {
        var pedido = await CriarAsync();
        await GravarAsync(pedido, Item(1, _azul));

        Assert.Equal(HttpStatusCode.NoContent, (await _papeleiro.DeleteAsync($"{Rota}/{pedido.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _papeleiro.DeleteAsync($"{Rota}/{pedido.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _papeleiro.GetAsync($"{Rota}/{pedido.Id}")).StatusCode);
        Assert.True(await _api.NoBancoAsync(b => b.Auditorias.AnyAsync(a => a.RegistroId == pedido.Id && a.Acao == AcaoAuditoria.Excluiu)));
    }

    // CA86: enviado, e também o devolvido para rascunho depois de enviado.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Pedido_ja_enviado_nao_e_apagado(bool devolvido)
    {
        var pedido = await CriarAsync();
        await _api.NoBancoAsync(async b =>
        {
            var gravado = await b.Pedidos.SingleAsync(p => p.Id == pedido.Id);
            b.Add(gravado.MudarSituacao(StatusPedido.Enviado, QuemMuda.Papeleiro, new(DadosValidos: true, ConferenciaConfirmada: true), null, Agora).Historico!);
            if (devolvido)
                b.Add(gravado.MudarSituacao(StatusPedido.Rascunho, QuemMuda.Papeleiro, new(Motivo: "Ajustar"), null, Agora).Historico!);
            await b.SaveChangesAsync();
            return true;
        });

        var resposta = await _papeleiro.DeleteAsync($"{Rota}/{pedido.Id}");

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains("já foi enviado", await resposta.Content.ReadAsStringAsync());
        Assert.True(await _api.NoBancoAsync(b => b.Pedidos.AnyAsync(p => p.Id == pedido.Id)));
    }
}
