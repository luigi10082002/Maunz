using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Maunz.Api.Testes.Apoio;
using Maunz.Api.Modulos.Receber.Dominio;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Solicitações, cancelamento e comentários (S4 P5): CA94, CA95 e CA96.</summary>
[Collection(BancoColecao.Nome)]
public sealed class PedidosSolicitacaoTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/pedidos";
    private static readonly DateTimeOffset Agora = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    private const int Prazo = 15;
    private const string Solicitacoes = "/api/v1/solicitacoes";
    private readonly Relogio _relogio = new();
    private ApiFactory _api = null!;
    private string _conexao = null!;
    private HttpClient _papeleiro = null!;
    private Guid _cliente, _conta, _modelo, _preto, _azul, _espiral, _elastico, _tinta, _ficha;

    public async Task InitializeAsync()
    {
        _conexao = await banco.CriarBancoAsync();
        _api = new ApiFactory(_conexao, _relogio);
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        await _api.NoBancoAsync(async b =>
        {
            var conta = new Usuario(Guid.NewGuid(), "Ana", "ana@exemplo.com", Agora);
            b.Add(conta);
            var cliente = new Cliente("Ana Souza", "ana@exemplo.com", null, null, null, null, Agora);
            b.Entry(cliente).Property(c => c.UsuarioId).CurrentValue = conta.Id;
            var papel = new Papel(Guid.NewGuid(), "Sulfite 90 g", 90, 0.11m);
            var medidas = new MedidasModelo(145m, 215m, 140m, 210m, 96, 1.9m, 16, 8m, 2.5m, 20m, 3m, 190m, 10m);
            var modelo = new Modelo(papel.Id, "A5", null, "caderno", "wire-o", medidas, 74m, 7, null, Agora);
            modelo.Atualizar(papel.Id, "A5", null, "caderno", "wire-o", medidas, 74m, 7, true, Agora);
            var parte = new Parte(Guid.NewGuid(), modelo.Id, "elastico", "Elástico", PermissaoParte.Lista, true, 1);
            var preto = new Opcao(Guid.NewGuid(), parte.Id, "Preto", "{}", 0m, true, true, 1);
            var azul = new Opcao(Guid.NewGuid(), parte.Id, "Azul", "{}", 6m, false, true, 2);
            var espiral = new Insumo("Wire-o", UnidadeMedida.Un, 1.5m, 0m, null, Agora);
            var elastico = new Insumo("Elástico", UnidadeMedida.M, 0.8m, 0m, null, Agora);
            var tinta = new Insumo("Ilhós azul", UnidadeMedida.Un, 0.25m, 0m, null, Agora);
            var ficha = new FichaTecnica(modelo.Id, 1, true, null, null, Agora);
            b.AddRange(cliente, papel, modelo, parte, preto, azul, espiral, elastico, tinta, ficha,
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, espiral.Id, OrigemConsumo.Base, null, TipoConsumo.Fixo, 1m, null),
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, elastico.Id, OrigemConsumo.Base, null, TipoConsumo.Formula, null, CorteElastico.Nome),
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, tinta.Id, OrigemConsumo.Opcao, azul.Id, TipoConsumo.Fixo, 2m, null));
            await b.SaveChangesAsync();
            (_cliente, _conta, _modelo, _preto, _azul) = (cliente.Id, conta.Id, modelo.Id, preto.Id, azul.Id);
            (_espiral, _elastico, _tinta, _ficha) = (espiral.Id, elastico.Id, tinta.Id, ficha.Id);
            return true;
        });
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    /// <summary>Hora de verdade, até o teste fixar uma.</summary>
    private sealed class Relogio : TimeProvider
    {
        public DateTimeOffset? Fixo { get; set; }
        public override DateTimeOffset GetUtcNow() => Fixo ?? base.GetUtcNow();
    }

    /// <summary>Rascunho com um item azul (R$ 80,00 cada).</summary>
    private async Task<PedidoResposta> RascunhoAsync(int quantidade = 1, Guid? opcao = null)
    {
        var pedido = (await (await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(_cliente))).Content.ReadFromJsonAsync<PedidoResposta>())!;
        var resposta = await _papeleiro.PutAsJsonAsync($"{Rota}/{pedido.Id}/itens",
            new ItensEntrada([new ItemEntrada(_modelo, quantidade, [opcao ?? _azul])], pedido.Versao));
        return await LerAsync(resposta);
    }

    private static async Task<PedidoResposta> LerAsync(HttpResponseMessage resposta)
    {
        Assert.True(resposta.StatusCode == HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<PedidoResposta>())!;
    }

    private Task<HttpResponseMessage> EnviarAsync(PedidoResposta p, bool? conferencia = true, decimal? total = null) =>
        _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/envio", new EnvioEntrada(conferencia, total ?? p.Total, p.Versao));

    private Task<HttpResponseMessage> AceitarAsync(PedidoResposta p, int? prazo = Prazo) =>
        _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/aceite", new AceiteEntrada(prazo, p.Versao));

    private async Task<PedidoResposta> EnviadoAsync(int quantidade = 1) => await LerAsync(await EnviarAsync(await RascunhoAsync(quantidade)));

    private static async Task<string[]> CamposAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return [.. doc.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name)];
    }

    /// <summary>Pedido fechado de duas peças: total R$ 160,00, sinal e saldo de R$ 80,00.</summary>
    private async Task<PedidoResposta> FechadoAsync() => await LerAsync(await AceitarAsync(await EnviadoAsync(quantidade: 2)));

    private async Task<PedidoResposta> ObterAsync(Guid id) => (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{id}"))!;

    private Task<HttpResponseMessage> SolicitarAsync(PedidoResposta p, string? descricao = "Trocar o elástico") =>
        _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/solicitacoes", new SolicitacaoEntrada(descricao, p.Versao));

    private static async Task<SolicitacaoResposta> SolicitacaoAsync(HttpResponseMessage resposta)
    {
        Assert.True(resposta.IsSuccessStatusCode, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<SolicitacaoResposta>())!;
    }

    private async Task<SolicitacaoResposta> AbertaAsync(PedidoResposta p) => await SolicitacaoAsync(await SolicitarAsync(p));

    private Task<HttpResponseMessage> ResponderAsync(SolicitacaoResposta s, string decisao, string? resposta = null, decimal? novoTotal = null, DateOnly? entrega = null) =>
        _papeleiro.PostAsJsonAsync($"{Solicitacoes}/{s.Id}/resposta", new RespostaEntrada(decisao, resposta, novoTotal, entrega, s.VersaoPedido));

    private Task<HttpResponseMessage> ConfirmarAsync(SolicitacaoResposta s, bool? confirma) =>
        _papeleiro.PostAsJsonAsync($"{Solicitacoes}/{s.Id}/confirmacao", new ConfirmacaoEntrada(confirma, s.VersaoPedido));

    private Task<HttpResponseMessage> CancelarAsync(PedidoResposta p, string? motivo = "Desisti", bool direto = false) =>
        _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/cancelamento", new CancelamentoEntrada(motivo, p.Versao, direto));

    private static async Task<CancelamentoResposta> CanceladoAsync(HttpResponseMessage resposta)
    {
        Assert.True(resposta.StatusCode == HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<CancelamentoResposta>())!;
    }

    private Task<List<(TipoCobranca Tipo, decimal Valor, bool Cancelada)>> CobrancasAsync(Guid pedidoId) => _api.NoBancoAsync(async b =>
        (await b.ContasReceber.AsNoTracking().Where(c => c.PedidoId == pedidoId).ToListAsync())
            .Select(c => (c.Tipo, c.Valor, c.CanceladaEm != null)).OrderBy(c => c.Tipo).ToList());

    private Task<List<string>> AvisosAsync(Guid pedidoId) => _api.NoBancoAsync(async b =>
        await b.Notificacoes.Where(n => n.PedidoId == pedidoId).OrderBy(n => n.Id).Select(n => n.Tipo).ToListAsync());

    private Task<(Guid Vigente, DateOnly? Entrega)> PedidoNoBancoAsync(Guid id) => _api.NoBancoAsync(async b =>
    {
        var p = await b.Pedidos.AsNoTracking().SingleAsync(x => x.Id == id);
        return (p.VersaoVigenteId!.Value, p.EntregaPrevista);
    });

    [Fact]
    public async Task So_uma_solicitacao_aberta_por_pedido_e_a_descricao_e_obrigatoria()
    {
        var pedido = await FechadoAsync();
        Assert.Equal(["descricao"], await CamposAsync(await SolicitarAsync(pedido, "  ")));

        var primeira = await AbertaAsync(pedido);
        Assert.Equal(("alteracao", "pendente", 160m), (primeira.Tipo, primeira.Situacao, primeira.TotalAtual));
        Assert.Equal(pedido.Versao + 1, primeira.VersaoPedido);

        var atual = await ObterAsync(pedido.Id);
        Assert.Equal(HttpStatusCode.Conflict, (await SolicitarAsync(atual)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await CancelarAsync(atual)).StatusCode);
        var lista = await _papeleiro.GetFromJsonAsync<List<SolicitacaoResposta>>($"{Rota}/{pedido.Id}/solicitacoes");
        Assert.Equal(primeira.Id, Assert.Single(lista!).Id);
        Assert.Contains("solicitacao_criada", await AvisosAsync(pedido.Id));
    }

    [Fact]
    public async Task Negar_exige_motivo_e_nao_muda_o_pedido()
    {
        var pedido = await FechadoAsync();
        var antes = await PedidoNoBancoAsync(pedido.Id);
        var solicitacao = await AbertaAsync(pedido);
        Assert.Equal(["resposta"], await CamposAsync(await ResponderAsync(solicitacao, "negar")));
        Assert.Equal(["decisao"], await CamposAsync(await ResponderAsync(solicitacao, "talvez")));

        var negada = await SolicitacaoAsync(await ResponderAsync(solicitacao, "negar", "Já foi cortado."));

        Assert.Equal(("negada", "Já foi cortado."), (negada.Situacao, negada.Resposta));
        Assert.Equal(antes, await PedidoNoBancoAsync(pedido.Id));
        Assert.Contains("solicitacao_respondida", await AvisosAsync(pedido.Id));
        await AbertaAsync(await ObterAsync(pedido.Id)); // resolvida, outra pode ser aberta
    }

    [Fact]
    public async Task Aceite_sem_preco_nem_prazo_encerra_sem_versao_nova()
    {
        var pedido = await FechadoAsync();
        var antes = await PedidoNoBancoAsync(pedido.Id);

        var aceita = await SolicitacaoAsync(await ResponderAsync(await AbertaAsync(pedido), "aceitar"));

        Assert.Equal(("aceita", (decimal?)null), (aceita.Situacao, aceita.NovoTotal));
        Assert.Equal(antes, await PedidoNoBancoAsync(pedido.Id));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Novo_preco_so_vale_depois_da_confirmacao_e_recusado_nada_muda(bool confirma)
    {
        var pedido = await FechadoAsync();
        var antes = await PedidoNoBancoAsync(pedido.Id);
        var entrega = new DateOnly(2030, 1, 10);

        var proposta = await SolicitacaoAsync(await ResponderAsync(await AbertaAsync(pedido), "aceitar", "Acréscimo da peça", 175m, entrega));

        Assert.Equal(("aguardando_cliente", 160m, 175m), (proposta.Situacao, proposta.TotalAtual, proposta.NovoTotal!.Value));
        Assert.Equal((await ObterAsync(pedido.Id)).Itens.Select(i => (i.Modelo, i.Quantidade, i.PrecoUnitario)), proposta.ItensPropostos!.Select(i => (i.Modelo, i.Quantidade, i.PrecoUnitario)));
        Assert.Equal(antes, await PedidoNoBancoAsync(pedido.Id));
        Assert.Equal([(TipoCobranca.Sinal, 80m, false), (TipoCobranca.Saldo, 80m, false)], await CobrancasAsync(pedido.Id));
        Assert.Equal(["confirma"], await CamposAsync(await ConfirmarAsync(proposta, null)));

        var final = await SolicitacaoAsync(await ConfirmarAsync(proposta, confirma));

        var total = confirma ? 175m : 160m;
        Assert.Equal((confirma ? "aceita" : "recusada_cliente", total), (final.Situacao, final.TotalAtual));
        Assert.Equal(total, (await ObterAsync(pedido.Id)).Total);
        var depois = await PedidoNoBancoAsync(pedido.Id);
        if (confirma) Assert.Equal(entrega, depois.Entrega);
        else Assert.Equal(antes, depois);
        Assert.Equal([(TipoCobranca.Sinal, 80m, false), (TipoCobranca.Saldo, total - 80m, false)], await CobrancasAsync(pedido.Id));
        Assert.Contains(confirma ? "solicitacao_confirmada" : "solicitacao_recusada", await AvisosAsync(pedido.Id));
        // A versão antiga fica como estava; a nova, só quando confirmada, leva o consumo.
        var versoes = await _api.NoBancoAsync(b => b.PedidoVersoes.AsNoTracking().Where(v => v.PedidoId == pedido.Id).OrderBy(v => v.Numero).ToListAsync());
        Assert.Equal([160m, 175m], versoes.Select(v => v.Total));
        Assert.Equal(confirma, versoes[1].AceitoPapeleiroEm != null);
        Assert.Equal(confirma ? 6 : 3, await _api.NoBancoAsync(b => b.ItemConsumos.CountAsync()));
        // Repetir a mesma resposta não grava de novo.
        Assert.Equal(final.VersaoPedido, (await SolicitacaoAsync(await ConfirmarAsync(proposta, confirma))).VersaoPedido);
        Assert.Equal(HttpStatusCode.Conflict, (await ConfirmarAsync(proposta, !confirma)).StatusCode);
    }

    // BUG30.
    [Fact]
    public async Task proposta_com_itens_novos_muda_ficha_e_consumo()
    {
        var pedido = await FechadoAsync();
        var item = pedido.Itens[0].Id;
        var aberta = await SolicitacaoAsync(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/solicitacoes",
            new { descricao = "Três, com elástico preto", versao = pedido.Versao, itens = new[] { new ItemEntrada(_modelo, 3, [_preto], Id: item) } }));
        Assert.Equal((222m, 3), (aberta.NovoTotal!.Value, (int)aberta.ItensPropostos!.Single().Quantidade));

        // Aceitar sem preço nem prazo já propõe os itens pedidos: o preço mudou, então espera o cliente.
        var proposta = await SolicitacaoAsync(await ResponderAsync(aberta, "aceitar"));
        Assert.Equal(("aguardando_cliente", 222m), (proposta.Situacao, proposta.NovoTotal!.Value));
        Assert.Equal(160m, (await ObterAsync(pedido.Id)).Total);

        await SolicitacaoAsync(await ConfirmarAsync(proposta, true));

        var depois = await ObterAsync(pedido.Id);
        var novo = depois.Itens.Single();
        Assert.Equal((222m, 3, "Preto"), (depois.Total, (int)novo.Quantidade, novo.Opcoes.Single().Nome));
        // Consumo do item novo, pela ficha: sem o ilhós azul.
        var consumo = await _api.NoBancoAsync(b => b.ItemConsumos.AsNoTracking().Where(c => c.ItemId == novo.Id).ToDictionaryAsync(c => c.InsumoId, c => c.Quantidade));
        Assert.Equal(new[] { _espiral, _elastico }.Order(), consumo.Keys.Order());
        Assert.Equal(3m, consumo[_espiral]);
        Assert.Equal([(TipoCobranca.Sinal, 80m, false), (TipoCobranca.Saldo, 142m, false)], await CobrancasAsync(pedido.Id));
    }

    // A peça que não mudou fica com o preço combinado, mesmo com o catálogo mais caro; o recusado não grava nada.
    [Fact]
    public async Task Peca_sem_mudanca_mantem_o_preco_e_item_invalido_nao_abre_solicitacao()
    {
        var pedido = await FechadoAsync();
        var igual = new ItemEntrada(_modelo, 2, [_azul], Id: pedido.Itens[0].Id);
        var semItens = await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/solicitacoes", new SolicitacaoEntrada("Nada", pedido.Versao, Itens: []));
        Assert.Equal(["itens"], await CamposAsync(semItens));
        var ruim = await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/solicitacoes",
            new SolicitacaoEntrada("Outro", pedido.Versao, Itens: [igual, new ItemEntrada(_modelo, 1, [Guid.NewGuid()])]));
        Assert.Contains("itens[1].opcoes", await CamposAsync(ruim));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE modelo SET preco_base = 100 WHERE id = {_modelo}"));

        var aberta = await SolicitacaoAsync(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/solicitacoes",
            new SolicitacaoEntrada("Mais um, preto", pedido.Versao, Itens: [igual, new ItemEntrada(_modelo, 1, [_preto])])));

        Assert.Equal(260m, aberta.NovoTotal);
        var proposta = await SolicitacaoAsync(await ResponderAsync(aberta, "aceitar"));
        await SolicitacaoAsync(await ConfirmarAsync(proposta, true));
        Assert.Equal([80m, 100m], (await ObterAsync(pedido.Id)).Itens.Select(i => i.PrecoUnitario));
    }

    [Fact]
    public async Task Proposta_nao_desce_abaixo_do_sinal_nem_marca_entrega_no_passado()
    {
        var solicitacao = await AbertaAsync(await FechadoAsync());

        Assert.Equal(["novoTotal"], await CamposAsync(await ResponderAsync(solicitacao, "aceitar", novoTotal: 79.99m)));
        Assert.Equal(["novaEntrega"], await CamposAsync(await ResponderAsync(solicitacao, "aceitar", entrega: new DateOnly(2020, 1, 1))));
        var proposta = await SolicitacaoAsync(await ResponderAsync(solicitacao, "aceitar", novoTotal: 80m));
        await SolicitacaoAsync(await ConfirmarAsync(proposta, true));

        Assert.Equal([(TipoCobranca.Sinal, 80m, false), (TipoCobranca.Saldo, 80m, true)], await CobrancasAsync(solicitacao.PedidoId));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Antes_do_fechamento_cancela_na_hora_com_motivo(bool enviado)
    {
        var pedido = enviado ? await EnviadoAsync() : await RascunhoAsync();
        Assert.Equal(["motivo"], await CamposAsync(await CancelarAsync(pedido, " ")));
        Assert.Equal(HttpStatusCode.Conflict, (await SolicitarAsync(pedido)).StatusCode);

        var cancelado = await CanceladoAsync(await CancelarAsync(pedido));

        Assert.Equal(("cancelado", (SolicitacaoResposta?)null), (cancelado.Pedido.Situacao, cancelado.Solicitacao));
        Assert.Contains("pedido_cancelado", await AvisosAsync(pedido.Id));
        Assert.Equal("Desisti", await _api.NoBancoAsync(b => b.Historicos.Where(h => h.PedidoId == pedido.Id && h.Para == StatusPedido.Cancelado).Select(h => h.Observacao).SingleAsync()));
        // Repetir devolve o pedido sem gravar.
        Assert.Equal(cancelado.Pedido.Versao, (await CanceladoAsync(await CancelarAsync(pedido))).Pedido.Versao);
    }

    [Fact]
    public async Task Cancelamento_aceito_cancela_o_pedido_e_as_cobrancas_mantendo_o_historico()
    {
        var pedido = await FechadoAsync();
        var pedida = await CanceladoAsync(await CancelarAsync(pedido));
        Assert.Equal(("aguardando_sinal", "cancelamento"), (pedida.Pedido.Situacao, pedida.Solicitacao!.Tipo));
        Assert.Equal(["decisao"], await CamposAsync(await ResponderAsync(pedida.Solicitacao, "aceitar", novoTotal: 100m)));

        var aceita = await SolicitacaoAsync(await ResponderAsync(pedida.Solicitacao, "aceitar"));

        Assert.Equal("aceita", aceita.Situacao);
        Assert.Equal("cancelado", (await ObterAsync(pedido.Id)).Situacao);
        Assert.Equal([(TipoCobranca.Sinal, 80m, true), (TipoCobranca.Saldo, 80m, true)], await CobrancasAsync(pedido.Id));
        Assert.Equal(4, await _api.NoBancoAsync(b => b.Historicos.CountAsync(h => h.PedidoId == pedido.Id)));
        Assert.Contains("pedido_cancelado", await AvisosAsync(pedido.Id));
    }

    [Fact]
    public async Task Cancelamento_direto_da_papelaria_retira_a_solicitacao_aberta()
    {
        var pedido = await FechadoAsync();
        var aberta = await AbertaAsync(pedido);

        var cancelado = await CanceladoAsync(await CancelarAsync(await ObterAsync(pedido.Id), direto: true));

        Assert.Equal("cancelado", cancelado.Pedido.Situacao);
        Assert.Equal(StatusSolicitacao.Retirada, await _api.NoBancoAsync(b => b.Solicitacoes.Where(s => s.Id == aberta.Id).Select(s => s.Status).SingleAsync()));
        Assert.All(await CobrancasAsync(pedido.Id), c => Assert.True(c.Cancelada));
    }

    [Theory]
    [InlineData(StatusPedido.EmProducao)]
    [InlineData(StatusPedido.Pronto)]
    [InlineData(StatusPedido.Entregue)]
    public async Task Em_producao_em_diante_nao_aceita_solicitacao_nem_cancelamento(StatusPedido status)
    {
        var pedido = await FechadoAsync();
        await _api.NoBancoAsync(b => b.Pedidos.Where(p => p.Id == pedido.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, status)));

        Assert.Equal(HttpStatusCode.Conflict, (await SolicitarAsync(pedido)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await CancelarAsync(pedido)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await CancelarAsync(pedido, direto: true)).StatusCode);
    }

    [Fact]
    public async Task Retirar_so_antes_da_resposta_e_repetir_e_seguro()
    {
        var solicitacao = await AbertaAsync(await FechadoAsync());
        var rota = $"{Solicitacoes}/{solicitacao.Id}?versao={solicitacao.VersaoPedido}";

        Assert.Equal(HttpStatusCode.NoContent, (await _papeleiro.DeleteAsync(rota)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _papeleiro.DeleteAsync(rota)).StatusCode);

        var outra = await AbertaAsync(await ObterAsync(solicitacao.PedidoId));
        var negada = await SolicitacaoAsync(await ResponderAsync(outra, "negar", "Não dá."));
        Assert.Equal(HttpStatusCode.Conflict, (await _papeleiro.DeleteAsync($"{Solicitacoes}/{outra.Id}?versao={negada.VersaoPedido}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ResponderAsync(outra with { Id = Guid.NewGuid() }, "aceitar")).StatusCode);
    }

    [Fact]
    public async Task Versao_antiga_recebe_409()
    {
        var pedido = await FechadoAsync();
        var solicitacao = await AbertaAsync(pedido);
        var antiga = solicitacao with { VersaoPedido = pedido.Versao };

        Assert.Equal(HttpStatusCode.Conflict, (await ResponderAsync(antiga, "aceitar")).StatusCode);
        var proposta = await SolicitacaoAsync(await ResponderAsync(solicitacao, "aceitar", novoTotal: 170m));
        Assert.Equal(HttpStatusCode.Conflict, (await ConfirmarAsync(proposta with { VersaoPedido = solicitacao.VersaoPedido }, true)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await CancelarAsync(pedido, direto: true)).StatusCode);
    }

    [Fact]
    public async Task Duas_respostas_ao_mesmo_tempo_so_uma_vale()
    {
        var solicitacao = await AbertaAsync(await FechadoAsync());

        var respostas = await Task.WhenAll(
            ResponderAsync(solicitacao, "aceitar", novoTotal: 170m),
            ResponderAsync(solicitacao, "negar", "Não dá."));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respostas.Select(r => r.StatusCode).Order());
        Assert.Equal(solicitacao.VersaoPedido + 1, (await ObterAsync(solicitacao.PedidoId)).Versao);
    }

    [Fact]
    public async Task Duas_solicitacoes_ao_mesmo_tempo_abrem_uma()
    {
        var pedido = await FechadoAsync();

        var respostas = await Task.WhenAll(SolicitarAsync(pedido), SolicitarAsync(pedido));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], respostas.Select(r => r.StatusCode).Order());
    }

    [Fact]
    public async Task Comentario_exige_texto_e_aparece_na_ordem()
    {
        var pedido = await RascunhoAsync();
        var rota = $"{Rota}/{pedido.Id}/comentarios";
        Assert.Equal(["texto"], await CamposAsync(await _papeleiro.PostAsJsonAsync(rota, new ComentarioEntrada(" "))));

        foreach (var texto in new[] { "Primeiro", "Segundo" })
            Assert.Equal(HttpStatusCode.Created, (await _papeleiro.PostAsJsonAsync(rota, new ComentarioEntrada(texto))).StatusCode);

        var lista = (await _papeleiro.GetFromJsonAsync<List<ComentarioResposta>>(rota))!;
        Assert.Equal(["Primeiro", "Segundo"], lista.Select(c => c.Texto));
        Assert.All(lista, c => Assert.Equal("Beto", c.Autor));
        Assert.Equal(HttpStatusCode.NotFound, (await _papeleiro.GetAsync($"{Rota}/{Guid.NewGuid()}/comentarios")).StatusCode);
    }

    [Fact]
    public async Task Cada_passo_da_solicitacao_avisa_quem_precisa()
    {
        var pedido = await FechadoAsync();
        var proposta = await SolicitacaoAsync(await ResponderAsync(await AbertaAsync(pedido), "aceitar", novoTotal: 170m));
        await SolicitacaoAsync(await ConfirmarAsync(proposta, true));
        var cancelamento = (await CanceladoAsync(await CancelarAsync(await ObterAsync(pedido.Id)))).Solicitacao!;
        await SolicitacaoAsync(await ResponderAsync(cancelamento, "aceitar"));

        var avisos = await _api.NoBancoAsync(b => b.Notificacoes.Where(n => n.PedidoId == pedido.Id)
            .OrderBy(n => n.CriadoEm).Select(n => new { n.Tipo, ParaOCliente = n.UsuarioId == _conta }).ToListAsync());

        Assert.Equal(
            [("solicitacao_criada", false), ("solicitacao_respondida", true), ("solicitacao_confirmada", false),
                ("solicitacao_criada", false), ("pedido_cancelado", true)],
            avisos.Where(a => a.Tipo.StartsWith("solicitacao") || a.Tipo == "pedido_cancelado").Select(a => (a.Tipo, a.ParaOCliente)));
    }

    [Fact]
    public async Task Dados_invalidos_nas_solicitacoes_respondem_422_no_campo()
    {
        var pedido = await FechadoAsync();
        Assert.Equal(["descricao"], await CamposAsync(await SolicitarAsync(pedido, "")));
        var solicitacao = await AbertaAsync(pedido);

        Assert.Equal(["resposta"], await CamposAsync(await ResponderAsync(solicitacao, "negar", " ")));
        Assert.Equal(["novoTotal"], await CamposAsync(await ResponderAsync(solicitacao, "aceitar", novoTotal: -1m)));
        Assert.Equal(["novoTotal"], await CamposAsync(await ResponderAsync(solicitacao, "aceitar", novoTotal: 79.99m)));
        Assert.Equal(solicitacao.VersaoPedido, (await ObterAsync(pedido.Id)).Versao);
    }

    [Fact]
    public async Task Rascunho_devolvido_depois_de_enviado_pode_ser_cancelado()
    {
        var enviado = await EnviadoAsync();
        var devolvido = await LerAsync(await _papeleiro.PostAsJsonAsync($"{Rota}/{enviado.Id}/devolucao", new DevolucaoEntrada("Rever a foto", enviado.Versao)));
        Assert.Equal("rascunho", devolvido.Situacao);

        var cancelado = await CanceladoAsync(await CancelarAsync(devolvido));

        Assert.Equal(("cancelado", devolvido.Total), (cancelado.Pedido.Situacao, cancelado.Pedido.Total));
        Assert.Equal(4, await _api.NoBancoAsync(b => b.Historicos.CountAsync(h => h.PedidoId == enviado.Id)));
    }

    [Fact]
    public async Task Banco_ocupado_responde_503_com_Retry_After()
    {
        var pedido = await FechadoAsync();
        await using var api = new ApiFactory(_conexao + ";Command Timeout=1", _relogio);
        var apressado = api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Caio", "caio@exemplo.com", "papeleiro"));
        // Outra conexão segura a linha do pedido até a API desistir.
        await using var trava = new NpgsqlConnection(_conexao);
        await trava.OpenAsync();
        await using var transacao = await trava.BeginTransactionAsync();
        await using var comando = new NpgsqlCommand($"SELECT 1 FROM pedido WHERE id = '{pedido.Id}' FOR UPDATE", trava, transacao);
        await comando.ExecuteScalarAsync();

        var resposta = await apressado.PostAsJsonAsync($"{Rota}/{pedido.Id}/solicitacoes", new SolicitacaoEntrada("Trocar", pedido.Versao));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(5), resposta.Headers.RetryAfter!.Delta);
        Assert.Contains("O sistema está ocupado", (await resposta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Estoque_recebe_403_em_todas_as_rotas_novas()
    {
        var estoque = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Edu", "edu@exemplo.com", "estoque"));
        var id = Guid.NewGuid();

        HttpResponseMessage[] respostas =
        [
            await estoque.PostAsJsonAsync($"{Rota}/{id}/cancelamento", new { }),
            await estoque.PostAsJsonAsync($"{Rota}/{id}/solicitacoes", new { }),
            await estoque.GetAsync($"{Rota}/{id}/solicitacoes"),
            await estoque.PostAsJsonAsync($"{Rota}/{id}/comentarios", new { }),
            await estoque.GetAsync($"{Rota}/{id}/comentarios"),
            await estoque.PostAsJsonAsync($"{Solicitacoes}/{id}/resposta", new { }),
            await estoque.PostAsJsonAsync($"{Solicitacoes}/{id}/confirmacao", new { }),
            await estoque.DeleteAsync($"{Solicitacoes}/{id}"),
        ];

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
    }
}
