using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Compras.Entrega;
using Maunz.Api.Modulos.Estoque.Entrega;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Baixa dos insumos ao iniciar a produção (CA132 a CA134). Reaproveita a loja das compras.</summary>
public sealed partial class ComprasTestes
{
    private static async Task PagarAsync(Loja loja, Guid pedido, string tipo = "sinal")
    {
        var cobrancas = await CenarioDePedido.LerAsync<CobrancasDoPedidoResposta>(await loja.Papeleiro.GetAsync($"{Pedidos}/{pedido}/cobrancas"));
        var cobranca = cobrancas.Cobrancas.Single(c => c.Tipo == tipo);
        if (tipo == "sinal")
            await CenarioDePedido.LerAsync<TermosResposta>(await loja.Papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido}/termos/aceite", new AceiteDosTermosEntrada(1)));
        using var envio = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/cobrancas/{cobranca.Id}/recebimentos")
        {
            Content = JsonContent.Create(new RecebimentoEntrada(cobranca.Valor, "pix", null, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)))),
        };
        envio.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        await CenarioDePedido.LerAsync<RecebimentoRegistradoResposta>(await loja.Papeleiro.SendAsync(envio), HttpStatusCode.Created);
    }

    private async Task<PedidoResposta> ComSinalAsync(Loja loja, int pecas)
    {
        var pedido = await PedidoAsync(loja, pecas, null);
        await PagarAsync(loja, pedido.Id);
        return await LerPedidoAsync(loja, pedido.Id);
    }

    private static async Task<PedidoResposta> LerPedidoAsync(Loja loja, Guid id) =>
        (await loja.Papeleiro.GetFromJsonAsync<PedidoResposta>($"{Pedidos}/{id}"))!;

    private static Task<HttpResponseMessage> MudarAsync(Loja loja, PedidoResposta pedido, string situacao) =>
        loja.Papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/situacao", new SituacaoEntrada(situacao, pedido.Versao));

    private static async Task<PedidoResposta> MudadoAsync(Loja loja, PedidoResposta pedido, string situacao) =>
        await CenarioDePedido.LerAsync<PedidoResposta>(await MudarAsync(loja, pedido, situacao));

    private Task<List<MovimentoEstoque>> BaixasAsync() =>
        _api.NoBancoAsync(b => b.MovimentosEstoque.AsNoTracking().Where(m => m.Tipo == TipoMovimento.SaidaProducao).ToListAsync());

    private Task<int> EntrarNoEstoqueAsync(params (Guid Insumo, decimal Quantidade)[] entradas) => _api.NoBancoAsync(async b =>
    {
        b.AddRange(entradas.Select(e => new MovimentoEstoque(e.Insumo, TipoMovimento.Sobra, e.Quantidade, 1m, null, null, null, null, DateTimeOffset.UtcNow)));
        return await b.SaveChangesAsync();
    });

    [Fact]
    public async Task baixa_igual_ao_consumo()
    {
        var loja = await LojaAsync();
        var pedido = await ComSinalAsync(loja, 3);
        await EntrarNoEstoqueAsync((loja.Wireo, 100m), (loja.Ilhos, 100m), (loja.Elastico, 100m));
        // O custo que vale para a baixa é o de agora, não o do aceite.
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE insumo SET custo_unitario = 9 WHERE id = {loja.Wireo}"));

        var emProducao = await MudadoAsync(loja, pedido, "em_producao");

        Assert.Null(emProducao.Alertas);
        var consumos = await _api.NoBancoAsync(b => b.ItemConsumos.AsNoTracking().ToListAsync());
        var baixas = await BaixasAsync();
        Assert.Equal(consumos.Select(c => (c.ItemId, c.InsumoId, -c.Quantidade)).Order(),
            baixas.Select(m => (m.ItemId!.Value, m.InsumoId, m.Quantidade)).Order());
        Assert.Equal(9m, baixas.Single(m => m.InsumoId == loja.Wireo).CustoUnitario);
        Assert.All(baixas, m => Assert.NotNull(m.CriadoPor));
        // A baixa não se estorna: a diferença se corrige com perda ou sobra (RN87).
        var estorno = await _estoque.PostAsJsonAsync($"/api/v1/estoque/movimentos/{baixas[0].Id}/estorno", new EstornoDeMovimentoEntrada("erro"));
        Assert.Equal(HttpStatusCode.Conflict, estorno.StatusCode);

        // O banco também recusa: baixa repetida, item fora da baixa e prioridade fora da faixa.
        async Task RecusaDoBancoAsync(string restricao, FormattableString sql) => Assert.Equal(restricao,
            (await Assert.ThrowsAsync<PostgresException>(() => _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(sql)))).ConstraintName);
        await RecusaDoBancoAsync("movimento_estoque_baixa_unica", $"""
            INSERT INTO movimento_estoque (insumo_id, tipo, quantidade, custo_unitario, item_id)
            SELECT insumo_id, tipo, quantidade, custo_unitario, item_id FROM movimento_estoque WHERE id = {baixas[0].Id}
            """);
        await RecusaDoBancoAsync("ck_movimento_estoque_item", $"""
            INSERT INTO movimento_estoque (insumo_id, tipo, quantidade, custo_unitario, item_id) VALUES ({loja.Wireo}, 'sobra', 1, 1, {baixas[0].ItemId})
            """);
        await RecusaDoBancoAsync("ck_pedido_prioridade", $"UPDATE pedido SET prioridade = 10 WHERE id = {pedido.Id}");
    }

    [Fact]
    public async Task repetir_nao_duplica()
    {
        var loja = await LojaAsync();
        var pedido = await ComSinalAsync(loja, 2);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => MudarAsync(loja, pedido, "em_producao")));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        await MudadoAsync(loja, pedido, "em_producao");
        Assert.Equal(3, (await BaixasAsync()).Count);
    }

    [Fact]
    public async Task saldo_negativo_avisa_e_segue()
    {
        var loja = await LojaAsync();
        var pedido = await ComSinalAsync(loja, 2);
        await EntrarNoEstoqueAsync((loja.Wireo, 2m), (loja.Ilhos, 1.5m), (loja.Elastico, 100m));

        var emProducao = await MudadoAsync(loja, pedido, "em_producao");

        Assert.Equal("em_producao", emProducao.Situacao);
        Assert.Equal("Saldo negativo de Ilhós: -2,5 un.", Assert.Single(emProducao.Alertas!));
        Assert.Equal(3, (await BaixasAsync()).Count);
    }

    [Fact]
    public async Task versao_alterada_usa_a_vigente()
    {
        var loja = await LojaAsync();
        var pedido = await ComSinalAsync(loja, 2);
        var aberta = await CenarioDePedido.LerAsync<SolicitacaoResposta>(await loja.Papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/solicitacoes",
            new SolicitacaoEntrada("Trocar a capa", pedido.Versao)), HttpStatusCode.Created);
        var proposta = await CenarioDePedido.LerAsync<SolicitacaoResposta>(await loja.Papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{aberta.Id}/resposta",
            new RespostaEntrada("aceitar", null, pedido.Total + 10m, null, aberta.VersaoPedido)));
        await CenarioDePedido.LerAsync<SolicitacaoResposta>(await loja.Papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{aberta.Id}/confirmacao",
            new ConfirmacaoEntrada(true, proposta.VersaoPedido)));

        await MudadoAsync(loja, await LerPedidoAsync(loja, pedido.Id), "em_producao");

        var vigentes = await _api.NoBancoAsync(b => (from p in b.Pedidos
                                                     join i in b.Itens on p.VersaoVigenteId equals (Guid?)i.VersaoId
                                                     where p.Id == pedido.Id
                                                     select i.Id).ToListAsync());
        var baixas = await BaixasAsync();
        Assert.Equal(3, baixas.Count);
        Assert.All(baixas, m => Assert.Equal(Assert.Single(vigentes), m.ItemId));
    }

    [Fact]
    public async Task pedido_sem_ficha_avisa()
    {
        var loja = await LojaAsync();
        await _api.NoBancoAsync(b => b.Set<FichaTecnicaItem>().ExecuteDeleteAsync());
        var pedido = await ComSinalAsync(loja, 2);

        var emProducao = await MudadoAsync(loja, pedido, "em_producao");

        Assert.Equal("em_producao", emProducao.Situacao);
        Assert.Contains("item 1 não tem consumo", Assert.Single(emProducao.Alertas!));
        Assert.Empty(await BaixasAsync());
    }

    [Fact]
    public async Task necessidade_apos_baixa()
    {
        var loja = await LojaAsync();
        var um = await ComSinalAsync(loja, 2);
        var dois = await ComSinalAsync(loja, 5);
        await EntrarNoEstoqueAsync((loja.Wireo, 4m));
        Assert.Equal(3m, Linha(await NecessidadesAsync(), loja.Wireo).Necessidade);

        await MudadoAsync(loja, um, "em_producao");

        var wireo = Linha(await NecessidadesAsync(), loja.Wireo);
        // O saldo já desceu com a baixa: só o outro pedido ainda consome.
        Assert.Equal((5m, 2m, 3m), (wireo.Consumo, wireo.Saldo, wireo.Necessidade));
        Assert.Equal(dois.Id, Assert.Single(wireo.Pedidos).PedidoId);
        Assert.Empty((await NecessidadesAsync()).ItensSemConsumo);
    }

    [Fact]
    public async Task fluxo_completo()
    {
        var loja = await LojaAsync();
        var aceito = await PedidoAsync(loja, 2, null);
        Assert.Equal("aguardando_sinal", aceito.Situacao);
        await PagarAsync(loja, aceito.Id);

        // Compra o que a lista pede de wire-o (uma caixa de 10) e recebe.
        var linha = Linha(await NecessidadesAsync(), loja.Wireo);
        var compra = await EnviarAsync(await CompraAsync(new(loja.Fornecedor, null, null,
            [new(loja.Wireo, linha.Embalagens, 15m, [new(aceito.Id, linha.Necessidade)])])));
        await CenarioDePedido.LerAsync<CompraResposta>(await ReceberCompraAsync(compra,
            new(DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1)), [new(Assert.Single(compra.Itens).Id, 10m)])), HttpStatusCode.Created);

        var pedido = await MudadoAsync(loja, await LerPedidoAsync(loja, aceito.Id), "em_producao");
        // Ilhós e elástico não foram comprados.
        Assert.Equal(2, pedido.Alertas!.Count);
        pedido = await MudadoAsync(loja, pedido, "pronto");
        await PagarAsync(loja, pedido.Id, "saldo");
        pedido = await MudadoAsync(loja, await LerPedidoAsync(loja, pedido.Id), "entregue");

        Assert.Equal("entregue", pedido.Situacao);
        Assert.Equal(8m, await _api.NoBancoAsync(b => b.MovimentosEstoque.Where(m => m.InsumoId == loja.Wireo).SumAsync(m => m.Quantidade)));
        Assert.DoesNotContain((await NecessidadesAsync()).Fornecedores, f => f.FornecedorId == loja.Fornecedor);
        Assert.Equal(3, (await BaixasAsync()).Count);
    }
}
