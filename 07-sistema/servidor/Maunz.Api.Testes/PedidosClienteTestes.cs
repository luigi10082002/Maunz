using Maunz.Api.Modulos.Usuarios.Entrega;
using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>Conta do cliente (S4 P6): CA11, CA45 e CA97, e o que o cliente pode em cada rota.</summary>
[Collection(BancoColecao.Nome)]
public sealed class PedidosClienteTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/pedidos";
    private const string Solicitacoes = "/api/v1/solicitacoes";
    private ApiFactory _api = null!;
    private CenarioDePedido _c = null!;
    private HttpClient _papeleiro = null!, _ana = null!, _bia = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _c = await CenarioDePedido.SemearAsync(_api);
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        _ana = Cliente("Ana", "ana@exemplo.com");
        _bia = Cliente("Bia", "bia@exemplo.com");
        (await _papeleiro.GetAsync("/api/v1/eu")).EnsureSuccessStatusCode();
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private HttpClient Cliente(string nome, string email, bool confirmado = true, Guid? sub = null) =>
        _api.ClienteCom(GeradorDeToken.GerarCliente(sub ?? Guid.NewGuid(), nome, email, confirmado));

    private Task<List<Cliente>> CadastrosAsync() => _api.NoBancoAsync(b => b.Clientes.AsNoTracking().OrderBy(c => c.Nome).ToListAsync());

    private async Task<PedidoResposta> CriarAsync(HttpClient quem, bool comItem = true) => await LerAsync<PedidoResposta>(
        await quem.PostAsJsonAsync(Rota, new PedidoEntrada(Itens: comItem ? [_c.Item()] : null)), HttpStatusCode.Created);

    private static async Task<PedidoResposta> EnviarAsync(HttpClient quem, PedidoResposta p) => await LerAsync<PedidoResposta>(
        await quem.PostAsJsonAsync($"{Rota}/{p.Id}/envio", new EnvioEntrada(true, p.Total, p.Versao)));

    private async Task<PedidoResposta> FechadoAsync()
    {
        var p = await EnviarAsync(_ana, await CriarAsync(_ana));
        return await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/aceite", new AceiteEntrada(10, p.Versao)));
    }

    private Task<List<string>> AvisosAsync(string tipo) => _api.NoBancoAsync(b =>
        (from n in b.Notificacoes join u in b.Usuarios on n.UsuarioId equals u.Id where n.Tipo == tipo select u.Email).ToListAsync());

    [Fact]
    public async Task Guarda_das_fotos_e_publica()
    {
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync("UPDATE papelaria SET dias_retencao_foto = 45"));
        var guarda = await _api.CreateClient().GetFromJsonAsync<GuardaDasFotosResposta>("/api/v1/papelaria/fotos");
        Assert.Equal((short)45, guarda!.DiasRetencaoFoto);
    }

    [Fact]
    public async Task Primeiro_acesso_cria_um_cadastro_so()
    {
        var chamadas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => _ana.GetAsync("/api/v1/eu")));
        Assert.All(chamadas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        var cadastro = Assert.Single(await CadastrosAsync());
        Assert.Equal(("Ana", "ana@exemplo.com"), (cadastro.Nome, cadastro.Email));
        Assert.NotNull(cadastro.UsuarioId);
    }

    [Fact]
    public async Task Ca45_cadastro_do_balcao_so_e_ligado_com_email_confirmado()
    {
        var balcao = await LerAsync<ClienteResposta>(await _papeleiro.PostAsJsonAsync("/api/v1/clientes",
            new { nome = "Caio Lima", email = "Caio@Exemplo.com" }), HttpStatusCode.Created);
        var doBalcao = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(balcao.Id)), HttpStatusCode.Created);
        var sub = Guid.NewGuid();
        var semConfirmar = Cliente("Caio", "caio@exemplo.com", confirmado: false, sub);

        (await semConfirmar.GetAsync("/api/v1/eu")).EnsureSuccessStatusCode();
        Assert.Null(Assert.Single(await CadastrosAsync()).UsuarioId);
        Assert.Equal(HttpStatusCode.NotFound, (await semConfirmar.GetAsync($"{Rota}/{doBalcao.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await semConfirmar.PostAsJsonAsync(Rota, new PedidoEntrada())).StatusCode);

        var confirmado = Cliente("Caio", "caio@exemplo.com", confirmado: true, sub);
        (await confirmado.GetAsync("/api/v1/eu")).EnsureSuccessStatusCode();
        Assert.Equal(balcao.Id, Assert.Single(await CadastrosAsync()).Id);
        Assert.Equal(HttpStatusCode.OK, (await confirmado.GetAsync($"{Rota}/{doBalcao.Id}")).StatusCode);
    }

    [Fact]
    public async Task Equipe_com_papel_cliente_nao_ganha_cadastro()
    {
        var equipe = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Duda", "duda@exemplo.com", "estoque", "cliente"));

        (await equipe.GetAsync("/api/v1/eu")).EnsureSuccessStatusCode();

        Assert.Empty(await CadastrosAsync());
    }

    [Fact]
    public async Task Ca97_rascunho_nasce_com_a_montagem_para_o_proprio_cliente()
    {
        (await _bia.GetAsync("/api/v1/eu")).EnsureSuccessStatusCode();
        var daBia = Assert.Single(await CadastrosAsync()).Id;

        // Tentar escolher cliente e canal não muda nada.
        var pedido = await LerAsync<PedidoResposta>(await _ana.PostAsJsonAsync(Rota, new PedidoEntrada(daBia, "balcao", [_c.Item(2)])), HttpStatusCode.Created);

        Assert.Equal(("rascunho", "site", "Ana", 160m), (pedido.Situacao, pedido.Canal, pedido.Cliente, pedido.Total));
        Assert.Equal(2, Assert.Single(pedido.Itens).Quantidade);
    }

    [Fact]
    public async Task Ca236_lista_do_cliente_filtra_por_situacao_so_nos_proprios()
    {
        var rascunho = await CriarAsync(_ana);
        var enviado = await EnviarAsync(_ana, await CriarAsync(_ana));
        await CriarAsync(_bia);

        async Task<IEnumerable<Guid>> ListarAsync(string situacao) =>
            (await LerAsync<ListaPaginada<PedidoResumo>>(await _ana.GetAsync($"{Rota}?situacao={situacao}"))).Itens.Select(p => p.Id);

        Assert.Equal([rascunho.Id], await ListarAsync("rascunho"));
        Assert.Equal([enviado.Id], await ListarAsync("enviado"));
        Assert.Empty(await ListarAsync("aguardando_sinal"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _ana.GetAsync($"{Rota}?situacao=qualquer")).StatusCode);
    }

    [Fact]
    public async Task Ca97_item_invalido_nao_cria_o_rascunho()
    {
        var resposta = await _ana.PostAsJsonAsync(Rota, new PedidoEntrada(Itens: [_c.Item(), new ItemEntrada(_c.Modelo, 0, [])]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        resposta = await _ana.PostAsJsonAsync(Rota, new PedidoEntrada(Itens: [new ItemEntrada(Guid.NewGuid(), 1, [])]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);

        Assert.Equal(0, await _api.NoBancoAsync(b => b.Pedidos.CountAsync()));
    }

    [Fact]
    public async Task Ca11_pedido_de_outra_pessoa_responde_404_em_todas_as_rotas()
    {
        var pedido = await FechadoAsync();
        var solicitacao = await LerAsync<SolicitacaoResposta>(
            await _ana.PostAsJsonAsync($"{Rota}/{pedido.Id}/solicitacoes", new SolicitacaoEntrada("Outra cor", pedido.Versao)), HttpStatusCode.Created);
        var versao = solicitacao.VersaoPedido;
        var id = $"{Rota}/{pedido.Id}";
        var daSolicitacao = $"{Solicitacoes}/{solicitacao.Id}";

        HttpResponseMessage[] respostas =
        [
            await _bia.GetAsync(id),
            await _bia.GetAsync($"{id}/resumo"),
            await _bia.PutAsJsonAsync($"{id}/itens", new ItensEntrada([_c.Item()], versao)),
            await _bia.DeleteAsync(id),
            await _bia.DeleteAsync($"{Rota}/{Guid.NewGuid()}"),
            await _bia.PostAsJsonAsync($"{id}/envio", new EnvioEntrada(true, pedido.Total, versao)),
            await _bia.PostAsJsonAsync($"{id}/cancelamento", new CancelamentoEntrada("Quero", versao)),
            await _bia.GetAsync($"{id}/solicitacoes"),
            await _bia.PostAsJsonAsync($"{id}/solicitacoes", new SolicitacaoEntrada("Minha", versao)),
            await _bia.GetAsync($"{id}/comentarios"),
            await _bia.PostAsJsonAsync($"{id}/comentarios", new ComentarioEntrada("Oi")),
            await _bia.PostAsJsonAsync($"{daSolicitacao}/confirmacao", new ConfirmacaoEntrada(true, versao)),
            await _bia.DeleteAsync($"{daSolicitacao}?versao={versao}"),
        ];

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.DoesNotContain("Ana", await respostas[0].Content.ReadAsStringAsync());
        var lista = await LerAsync<ListaPaginada<PedidoResumo>>(await _bia.GetAsync($"{Rota}?q={pedido.Numero}"));
        Assert.Empty(lista.Itens);
        Assert.Equal(versao, (await LerAsync<PedidoResposta>(await _ana.GetAsync(id))).Versao);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Comentarios.CountAsync()));
    }

    [Fact]
    public async Task Cliente_e_outros_papeis_nao_entram_nas_rotas_da_papelaria()
    {
        var p = await EnviarAsync(_ana, await CriarAsync(_ana));
        var id = $"{Rota}/{p.Id}";

        HttpResponseMessage[] doCliente =
        [
            await _ana.PostAsJsonAsync($"{id}/devolucao", new DevolucaoEntrada("x", p.Versao)),
            await _ana.PostAsJsonAsync($"{id}/aceite", new AceiteEntrada(10, p.Versao)),
            await _ana.PostAsJsonAsync($"{Solicitacoes}/{Guid.NewGuid()}/resposta", new RespostaEntrada("aceitar", Versao: p.Versao)),
            await _ana.GetAsync("/api/v1/papelaria"),
            await _ana.GetAsync("/api/v1/clientes"),
            await _ana.GetAsync("/api/v1/insumos"),
            await _ana.GetAsync("/api/v1/fornecedores"),
            await _ana.GetAsync("/api/v1/papeis"),
        ];
        Assert.All(doCliente, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));

        foreach (var papel in new[] { "estoque", "financeiro", "admin" })
        {
            var outro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), papel, $"{papel}@exemplo.com", papel));
            Assert.Equal(HttpStatusCode.Forbidden, (await outro.GetAsync(Rota)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await outro.GetAsync(id)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await outro.GetAsync($"{id}/comentarios")).StatusCode);
        }
    }

    [Fact]
    public async Task Cliente_cuida_do_proprio_pedido_e_a_papelaria_e_avisada()
    {
        var rascunho = await CriarAsync(_ana, comItem: false);
        var outro = await CriarAsync(_ana);
        Assert.Equal(HttpStatusCode.NoContent, (await _ana.DeleteAsync($"{Rota}/{outro.Id}")).StatusCode);
        var comItem = await LerAsync<PedidoResposta>(await _ana.PutAsJsonAsync($"{Rota}/{rascunho.Id}/itens", new ItensEntrada([_c.Item()], rascunho.Versao)));
        Assert.Equal(80m, (await LerAsync<ResumoResposta>(await _ana.GetAsync($"{Rota}/{rascunho.Id}/resumo"))).Total);
        var enviado = await EnviarAsync(_ana, comItem);
        Assert.Equal(["beto@exemplo.com"], await AvisosAsync("pedido_enviado"));
        await LerAsync<ComentarioResposta>(await _ana.PostAsJsonAsync($"{Rota}/{enviado.Id}/comentarios", new ComentarioEntrada("Sem pressa")), HttpStatusCode.Created);
        Assert.Single((await LerAsync<ListaPaginada<PedidoResumo>>(await _ana.GetAsync(Rota))).Itens);

        var cancelado = await LerAsync<CancelamentoResposta>(
            await _ana.PostAsJsonAsync($"{Rota}/{enviado.Id}/cancelamento", new CancelamentoEntrada("Desisti", enviado.Versao)));

        Assert.Equal("cancelado", cancelado.Pedido.Situacao);
        Assert.Equal(["beto@exemplo.com"], await AvisosAsync("pedido_cancelado"));
    }

    [Fact]
    public async Task Pedido_fechado_o_cliente_solicita_confirma_e_nao_cancela_direto()
    {
        var p = await FechadoAsync();
        Assert.Equal(["ana@exemplo.com"], await AvisosAsync("pedido_aceito"));
        var direto = await _ana.PostAsJsonAsync($"{Rota}/{p.Id}/cancelamento", new CancelamentoEntrada("Quero", p.Versao, Direto: true));
        Assert.Equal(HttpStatusCode.Forbidden, direto.StatusCode);

        var pedida = await LerAsync<CancelamentoResposta>(await _ana.PostAsJsonAsync($"{Rota}/{p.Id}/cancelamento", new CancelamentoEntrada("Desisti", p.Versao)));
        Assert.Equal(("aguardando_sinal", "cancelamento"), (pedida.Pedido.Situacao, pedida.Solicitacao!.Tipo));
        Assert.Equal(HttpStatusCode.NoContent,
            (await _ana.DeleteAsync($"{Solicitacoes}/{pedida.Solicitacao.Id}?versao={pedida.Pedido.Versao}")).StatusCode);

        var atual = await LerAsync<PedidoResposta>(await _ana.GetAsync($"{Rota}/{p.Id}"));
        var alteracao = await LerAsync<SolicitacaoResposta>(
            await _ana.PostAsJsonAsync($"{Rota}/{p.Id}/solicitacoes", new SolicitacaoEntrada("Capa nova", atual.Versao)), HttpStatusCode.Created);
        var proposta = await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"{Solicitacoes}/{alteracao.Id}/resposta",
            new RespostaEntrada("aceitar", NovoTotal: 90m, Versao: alteracao.VersaoPedido)));
        var confirmada = await LerAsync<SolicitacaoResposta>(await _ana.PostAsJsonAsync($"{Solicitacoes}/{alteracao.Id}/confirmacao",
            new ConfirmacaoEntrada(true, proposta.VersaoPedido)));

        Assert.Equal(("aceita", 90m), (confirmada.Situacao, confirmada.TotalAtual));
        Assert.Equal(["beto@exemplo.com"], await AvisosAsync("solicitacao_confirmada"));
    }
}
