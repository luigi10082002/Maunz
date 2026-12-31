using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Compras.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>Pedido ao fornecedor (CA122).</summary>
public sealed partial class ComprasTestes
{
    private const string Compras = "/api/v1/compras";

    private static CompraEntrada Entrada(Loja loja, decimal embalagens = 2m, Guid? pedido = null, int? versao = null) =>
        new(loja.Fornecedor, new DateOnly(2027, 1, 15), "Entregar à tarde",
            [new(loja.Wireo, embalagens, 30m, pedido is null ? null : [new(pedido, 2m)])], versao);

    private async Task<CompraResposta> CompraAsync(CompraEntrada entrada) =>
        await CenarioDePedido.LerAsync<CompraResposta>(await _estoque.PostAsJsonAsync(Compras, entrada), HttpStatusCode.Created);

    private async Task<CompraResposta> EnviarAsync(CompraResposta compra) =>
        await CenarioDePedido.LerAsync<CompraResposta>(await _estoque.PostAsJsonAsync($"{Compras}/{compra.Id}/envio", new CompraEnvioEntrada(compra.Versao)));

    private static async Task RecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string? campo = null)
    {
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.StatusCode == status, $"{(int)resposta.StatusCode}: {corpo}");
        if (campo is not null) Assert.Contains($"\"{campo}\"", corpo);
    }

    [Fact]
    public async Task cria_201_com_pedidos_atendidos()
    {
        var loja = await LojaAsync();
        var pedido = await PedidoAsync(loja, 2);

        var criada = await CompraAsync(new(loja.Fornecedor, null, null,
            [new(loja.Wireo, 1.5m, 30m, [new(pedido.Id, 2m)]), new(loja.Ilhos, 4m, 1m)]));

        Assert.Equal(("rascunho", "Norte", 31m, 1), (criada.Status, criada.Fornecedor, criada.Total, criada.Versao));
        var wireo = Assert.Single(criada.Itens, i => i.InsumoId == loja.Wireo);
        Assert.Equal((10m, 15m, 0m), (wireo.QuantidadePorEmbalagem, wireo.QuantidadeTotal, wireo.Recebido));
        var atendido = Assert.Single(wireo.Pedidos);
        Assert.Equal((pedido.Id, pedido.Numero, 2m), (atendido.PedidoId, atendido.Numero, atendido.Quantidade));
        // Sem vínculo com o fornecedor, a embalagem vale 1; sem pedido, compra manual (RN81).
        var ilhos = Assert.Single(criada.Itens, i => i.InsumoId == loja.Ilhos);
        Assert.Equal((1m, 4m), (ilhos.QuantidadePorEmbalagem, ilhos.QuantidadeTotal));
        Assert.Empty(ilhos.Pedidos);

        var lista = (await _estoque.GetFromJsonAsync<ListaPaginada<CompraResumoResposta>>($"{Compras}?status=rascunho&fornecedorId={loja.Fornecedor}"))!;
        Assert.Equal((criada.Id, 31m, 1), (Assert.Single(lista.Itens).Id, lista.Itens[0].Total, lista.Total));
        Assert.Empty((await _estoque.GetFromJsonAsync<ListaPaginada<CompraResumoResposta>>($"{Compras}?status=enviada"))!.Itens);
        await RecusaAsync(await _estoque.GetAsync($"{Compras}?status=x"), HttpStatusCode.UnprocessableEntity, "status");
        await RecusaAsync(await _estoque.GetAsync($"{Compras}/{Guid.NewGuid()}"), HttpStatusCode.NotFound);

        // O PUT troca os itens do rascunho (e os pedidos ligados).
        var editada = await CenarioDePedido.LerAsync<CompraResposta>(await _estoque.PutAsJsonAsync($"{Compras}/{criada.Id}", Entrada(loja, 3m, versao: 1)));
        Assert.Equal((2, 30m), (editada.Versao, Assert.Single(editada.Itens).QuantidadeTotal));
        Assert.Equal(0, await _api.NoBancoAsync(b => b.CompraItemPedidos.CountAsync()));
    }

    [Fact]
    public async Task pedido_nao_aceito_422()
    {
        var loja = await LojaAsync();
        var aguardando = await PedidoAsync(loja, 2, null);

        await RecusaAsync(await _estoque.PostAsJsonAsync(Compras, Entrada(loja, pedido: aguardando.Id)),
            HttpStatusCode.UnprocessableEntity, "itens[0].pedidos[0].pedidoId");
        await RecusaAsync(await _estoque.PostAsJsonAsync(Compras, new CompraEntrada(loja.Fornecedor, null, null,
            [new(loja.Wireo, 1m, 1m), new(loja.Ilhos, 1m, -1m)])), HttpStatusCode.UnprocessableEntity, "itens[1].precoTotal");
        await RecusaAsync(await _estoque.PostAsJsonAsync(Compras, new CompraEntrada(loja.Fornecedor, null, null,
            [new(loja.Wireo, 1m, 1m), new(loja.Wireo, 1m, 1m)])), HttpStatusCode.UnprocessableEntity, "itens[1].insumoId");
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Compras.CountAsync()));
    }

    [Fact]
    public async Task editar_enviada_409()
    {
        var loja = await LojaAsync();
        var enviada = await EnviarAsync(await CompraAsync(Entrada(loja)));
        Assert.Equal("enviada", enviada.Status);
        Assert.NotNull(enviada.EnviadaEm);

        await RecusaAsync(await _estoque.PutAsJsonAsync($"{Compras}/{enviada.Id}", Entrada(loja, versao: enviada.Versao)), HttpStatusCode.Conflict);
        await RecusaAsync(await _estoque.PostAsJsonAsync($"{Compras}/{enviada.Id}/envio", new CompraEnvioEntrada(enviada.Versao)), HttpStatusCode.Conflict);
        await RecusaAsync(await _estoque.DeleteAsync($"{Compras}/{enviada.Id}"), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task fornecedor_excluido_422()
    {
        var loja = await LojaAsync();
        var rascunho = await CompraAsync(Entrada(loja));
        Assert.Equal(HttpStatusCode.NoContent, (await _estoque.DeleteAsync($"/api/v1/fornecedores/{loja.Fornecedor}")).StatusCode);

        await RecusaAsync(await _estoque.PostAsJsonAsync(Compras, Entrada(loja)), HttpStatusCode.UnprocessableEntity, "fornecedorId");
        await RecusaAsync(await _estoque.PostAsJsonAsync($"{Compras}/{rascunho.Id}/envio", new CompraEnvioEntrada(rascunho.Versao)),
            HttpStatusCode.UnprocessableEntity, "fornecedorId");
        Assert.Equal("Norte", (await _estoque.GetFromJsonAsync<CompraResposta>($"{Compras}/{rascunho.Id}"))!.Fornecedor);
    }

    [Fact]
    public async Task versao_antiga_409()
    {
        var loja = await LojaAsync();
        var compra = await CompraAsync(Entrada(loja));
        await CenarioDePedido.LerAsync<CompraResposta>(await _estoque.PutAsJsonAsync($"{Compras}/{compra.Id}", Entrada(loja, 3m, versao: compra.Versao)));

        await RecusaAsync(await _estoque.PutAsJsonAsync($"{Compras}/{compra.Id}", Entrada(loja, versao: compra.Versao)), HttpStatusCode.Conflict);
        await RecusaAsync(await _estoque.PostAsJsonAsync($"{Compras}/{compra.Id}/envio", new CompraEnvioEntrada(compra.Versao)), HttpStatusCode.Conflict);
        await RecusaAsync(await _estoque.PostAsJsonAsync($"{Compras}/{compra.Id}/cancelamento", new CompraCancelamentoEntrada("x", compra.Versao)),
            HttpStatusCode.Conflict);
        await RecusaAsync(await _estoque.PutAsJsonAsync($"{Compras}/{compra.Id}", Entrada(loja)), HttpStatusCode.UnprocessableEntity, "versao");
    }

    [Fact]
    public async Task cancelar_libera_necessidade()
    {
        var loja = await LojaAsync();
        var pedido = await PedidoAsync(loja, 2);
        var enviada = await EnviarAsync(await CompraAsync(Entrada(loja, 1m, pedido.Id)));
        Assert.DoesNotContain((await NecessidadesAsync()).Fornecedores.SelectMany(f => f.Insumos), i => i.InsumoId == loja.Wireo);

        await RecusaAsync(await _estoque.PostAsJsonAsync($"{Compras}/{enviada.Id}/cancelamento", new CompraCancelamentoEntrada(" ", enviada.Versao)),
            HttpStatusCode.UnprocessableEntity, "motivo");
        var cancelada = await CenarioDePedido.LerAsync<CompraResposta>(await _estoque.PostAsJsonAsync($"{Compras}/{enviada.Id}/cancelamento",
            new CompraCancelamentoEntrada("Sem estoque no fornecedor", enviada.Versao)));

        Assert.Equal("cancelada", cancelada.Status);
        Assert.Equal("Entregar à tarde\nCancelada: Sem estoque no fornecedor", cancelada.Observacao);
        Assert.Equal(2m, Linha(await NecessidadesAsync(), loja.Wireo).Necessidade);
    }

    [Fact]
    public async Task edicoes_simultaneas_uma_409()
    {
        var loja = await LojaAsync();
        var compra = await CompraAsync(Entrada(loja));

        var respostas = await Task.WhenAll(new[] { 3m, 4m }.Select(e =>
            _estoque.PutAsJsonAsync($"{Compras}/{compra.Id}", Entrada(loja, e, versao: compra.Versao))));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respostas.Select(r => r.StatusCode).Order());
        var gravada = (await _estoque.GetFromJsonAsync<CompraResposta>($"{Compras}/{compra.Id}"))!;
        var vencedora = await CenarioDePedido.LerAsync<CompraResposta>(respostas.Single(r => r.IsSuccessStatusCode));
        Assert.Equal((2, Assert.Single(vencedora.Itens).Embalagens), (gravada.Versao, Assert.Single(gravada.Itens).Embalagens));
    }

    [Fact]
    public async Task envio_e_cancelamento_simultaneos_um_ganha()
    {
        var loja = await LojaAsync();
        var compra = await CompraAsync(Entrada(loja));

        var envio = _estoque.PostAsJsonAsync($"{Compras}/{compra.Id}/envio", new CompraEnvioEntrada(compra.Versao));
        var cancelamento = _estoque.PostAsJsonAsync($"{Compras}/{compra.Id}/cancelamento", new CompraCancelamentoEntrada("Desisti", compra.Versao));
        var respostas = await Task.WhenAll(envio, cancelamento);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respostas.Select(r => r.StatusCode).Order());
        var gravada = (await _estoque.GetFromJsonAsync<CompraResposta>($"{Compras}/{compra.Id}"))!;
        var enviou = respostas[0].IsSuccessStatusCode;
        Assert.Equal((enviou ? "enviada" : "cancelada", 2, enviou), (gravada.Status, gravada.Versao, gravada.EnviadaEm is not null));
    }

    [Fact]
    public async Task envio_sem_corpo_e_cancelamento_repetido()
    {
        var loja = await LojaAsync();
        var compra = await CompraAsync(Entrada(loja));
        async Task<HttpResponseMessage> EnviarSemCorpoAsync(int? versao)
        {
            var pedido = new HttpRequestMessage(HttpMethod.Post, $"{Compras}/{compra.Id}/envio");
            if (versao is not null) pedido.Headers.TryAddWithoutValidation("If-Match", $"\"{versao}\"");
            return await _estoque.SendAsync(pedido);
        }

        await RecusaAsync(await EnviarSemCorpoAsync(null), HttpStatusCode.UnprocessableEntity, "versao");
        await RecusaAsync(await EnviarSemCorpoAsync(9), HttpStatusCode.Conflict);
        var enviada = await CenarioDePedido.LerAsync<CompraResposta>(await EnviarSemCorpoAsync(compra.Versao));
        await RecusaAsync(await EnviarSemCorpoAsync(enviada.Versao), HttpStatusCode.Conflict);

        var cancelamento = new CompraCancelamentoEntrada("Desisti", enviada.Versao);
        for (var vez = 0; vez < 2; vez++)
        {
            var cancelada = await CenarioDePedido.LerAsync<CompraResposta>(await _estoque.PostAsJsonAsync($"{Compras}/{compra.Id}/cancelamento", cancelamento));
            Assert.Equal(("cancelada", 3), (cancelada.Status, cancelada.Versao));
        }
    }

    [Fact]
    public async Task compra_inexistente_404()
    {
        var loja = await LojaAsync();
        var url = $"{Compras}/{Guid.NewGuid()}";

        await RecusaAsync(await _estoque.PutAsJsonAsync(url, Entrada(loja, versao: 1)), HttpStatusCode.NotFound);
        await RecusaAsync(await _estoque.PostAsJsonAsync($"{url}/envio", new CompraEnvioEntrada(1)), HttpStatusCode.NotFound);
        await RecusaAsync(await _estoque.PostAsJsonAsync($"{url}/cancelamento", new CompraCancelamentoEntrada("x", 1)), HttpStatusCode.NotFound);
        await RecusaAsync(await _estoque.DeleteAsync(url), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task apagar_rascunho_ligado_204()
    {
        var loja = await LojaAsync();
        var pedido = await PedidoAsync(loja, 2);
        var compra = await CompraAsync(Entrada(loja, pedido: pedido.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await _estoque.DeleteAsync($"{Compras}/{compra.Id}")).StatusCode);

        await RecusaAsync(await _estoque.GetAsync($"{Compras}/{compra.Id}"), HttpStatusCode.NotFound);
        await RecusaAsync(await _estoque.DeleteAsync($"{Compras}/{compra.Id}"), HttpStatusCode.NotFound);
        Assert.Equal((0, 0), await _api.NoBancoAsync(async b => (await b.CompraItens.CountAsync(), await b.CompraItemPedidos.CountAsync())));
    }
}
