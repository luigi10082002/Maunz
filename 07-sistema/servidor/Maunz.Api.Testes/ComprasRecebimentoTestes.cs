using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Estoque.Entrega;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Compras.Entrega;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>Recebimento e entrada no estoque (CA123, CA124, CA179).</summary>
public sealed partial class ComprasTestes
{
    private static readonly DateOnly Chegada = new(2026, 12, 20);

    private Task<HttpResponseMessage> ReceberCompraAsync(CompraResposta compra, CompraRecebimentoEntrada entrada, string? chave = null)
    {
        var envio = new HttpRequestMessage(HttpMethod.Post, $"{Compras}/{compra.Id}/recebimentos") { Content = JsonContent.Create(entrada) };
        envio.Headers.Add("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        return _estoque.SendAsync(envio);
    }

    private static CompraRecebimentoEntrada Chegou(CompraResposta compra, decimal quantidade, bool excedente = false) =>
        new(Chegada, [new(Assert.Single(compra.Itens).Id, quantidade)], excedente);

    private async Task<CompraResposta> RecebidaAsync(CompraResposta compra, decimal quantidade, bool excedente = false) =>
        await CenarioDePedido.LerAsync<CompraResposta>(await ReceberCompraAsync(compra, Chegou(compra, quantidade, excedente)), HttpStatusCode.Created);

    private Task<decimal> SaldoAsync(Guid insumo) =>
        _api.NoBancoAsync(b => b.MovimentosEstoque.Where(m => m.InsumoId == insumo).SumAsync(m => m.Quantidade));

    [Fact]
    public async Task fluxo_pedido_a_estoque()
    {
        var loja = await LojaAsync();
        var pedido = await PedidoAsync(loja, 8);
        var linha = Linha(await NecessidadesAsync(), loja.Wireo);
        var compra = await EnviarAsync(await CompraAsync(new(loja.Fornecedor, null, null,
            [new(loja.Wireo, linha.Embalagens, 30m, [new(pedido.Id, linha.Necessidade)])])));

        var recebida = await RecebidaAsync(compra, 10m);

        Assert.Equal(("recebida", 3, 10m), (recebida.Status, recebida.Versao, Assert.Single(recebida.Itens).Recebido));
        Assert.Equal(10m, await SaldoAsync(loja.Wireo));
        Assert.DoesNotContain((await NecessidadesAsync()).Fornecedores.SelectMany(f => f.Insumos), i => i.InsumoId == loja.Wireo);
        await RecusaAsync(await ReceberCompraAsync(recebida, Chegou(recebida, 1m, true)), HttpStatusCode.Conflict);
        await RecusaAsync(await _estoque.PostAsJsonAsync($"{Compras}/{compra.Id}/cancelamento", new CompraCancelamentoEntrada("x", recebida.Versao)),
            HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task parcial_e_final()
    {
        var loja = await LojaAsync();
        var compra = await CompraAsync(Entrada(loja));
        await RecusaAsync(await ReceberCompraAsync(compra, Chegou(compra, 1m)), HttpStatusCode.Conflict);
        var enviada = await EnviarAsync(compra);

        var parcial = await RecebidaAsync(enviada, 8m);
        Assert.Equal(("recebida_parcial", 3, 8m), (parcial.Status, parcial.Versao, Assert.Single(parcial.Itens).Recebido));
        // A versão de antes do recebimento não cancela mais; a nova cancela o que falta, e o estoque fica.
        await RecusaAsync(await _estoque.PostAsJsonAsync($"{Compras}/{compra.Id}/cancelamento", new CompraCancelamentoEntrada("x", enviada.Versao)),
            HttpStatusCode.Conflict);
        var final = await RecebidaAsync(parcial, 12m);
        Assert.Equal(("recebida", 4, 20m), (final.Status, final.Versao, Assert.Single(final.Itens).Recebido));

        var outra = await RecebidaAsync(await EnviarAsync(await CompraAsync(Entrada(loja))), 5m);
        var cancelada = await CenarioDePedido.LerAsync<CompraResposta>(await _estoque.PostAsJsonAsync($"{Compras}/{outra.Id}/cancelamento",
            new CompraCancelamentoEntrada("Acabou", outra.Versao)));
        Assert.Equal(("cancelada", 5m), (cancelada.Status, Assert.Single(cancelada.Itens).Recebido));
        await RecusaAsync(await ReceberCompraAsync(cancelada, Chegou(cancelada, 1m)), HttpStatusCode.Conflict);
        Assert.Equal(25m, await SaldoAsync(loja.Wireo));
    }

    [Fact]
    public async Task idempotente()
    {
        var loja = await LojaAsync();
        var compra = await EnviarAsync(await CompraAsync(Entrada(loja)));
        var chave = Guid.NewGuid().ToString();

        for (var vez = 0; vez < 2; vez++)
        {
            var resposta = await CenarioDePedido.LerAsync<CompraResposta>(await ReceberCompraAsync(compra, Chegou(compra, 20m), chave), HttpStatusCode.Created);
            Assert.Equal(("recebida", 3), (resposta.Status, resposta.Versao));
        }
        await RecusaAsync(await ReceberCompraAsync(compra, Chegou(compra, 19m), chave), HttpStatusCode.Conflict);
        var outra = await EnviarAsync(await CompraAsync(Entrada(loja)));
        await RecusaAsync(await ReceberCompraAsync(outra, Chegou(outra, 20m), chave), HttpStatusCode.Conflict);
        await RecusaAsync(await ReceberCompraAsync(outra, Chegou(outra, 1m), new string('x', 65)), HttpStatusCode.UnprocessableEntity, "chaveIdempotencia");
        await RecusaAsync(await ReceberCompraAsync(outra, new(new DateOnly(2999, 1, 1), [new(Guid.NewGuid(), 1m)])),
            HttpStatusCode.UnprocessableEntity, "itens[0].itemId");
        await RecusaAsync(await ReceberCompraAsync(new CompraResposta(Guid.NewGuid(), 0, loja.Fornecedor, "", "enviada", null, null, null, 0, 1,
            default, default, outra.Itens), Chegou(outra, 1m)), HttpStatusCode.NotFound);
        Assert.Equal(20m, await SaldoAsync(loja.Wireo));
    }

    [Fact]
    public async Task inventario_e_recebimento_simultaneos()
    {
        var loja = await LojaAsync();
        for (var vez = 0; vez < 5; vez++)
        {
            var compra = await EnviarAsync(await CompraAsync(Entrada(loja)));
            var antes = await SaldoAsync(loja.Wireo);
            var contagem = new HttpRequestMessage(HttpMethod.Post, "/api/v1/estoque/inventarios")
            {
                Content = JsonContent.Create(new InventarioEntrada(DateTimeOffset.UtcNow, [new(loja.Wireo, 3m, antes)])),
            };
            contagem.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());

            var inventario = _estoque.SendAsync(contagem);
            var recebimento = ReceberCompraAsync(compra, Chegou(compra, 20m));
            await Task.WhenAll(inventario, recebimento);

            Assert.Equal(HttpStatusCode.Created, (await recebimento).StatusCode);
            // Ou a contagem entrou antes (3 + 20), ou a entrada antes e a contagem é recusada.
            var status = (await inventario).StatusCode;
            Assert.Contains(status, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
            Assert.Equal(status == HttpStatusCode.Created ? 23m : antes + 20m, await SaldoAsync(loja.Wireo));
        }
    }

    [Fact]
    public async Task simultaneo_um()
    {
        var loja = await LojaAsync();
        var compra = await EnviarAsync(await CompraAsync(Entrada(loja)));

        var respostas = await Task.WhenAll(ReceberCompraAsync(compra, Chegou(compra, 20m)), ReceberCompraAsync(compra, Chegou(compra, 20m)));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], respostas.Select(r => r.StatusCode).Order());
        Assert.Equal(20m, await SaldoAsync(loja.Wireo));
    }

    [Fact]
    public async Task excedente_confirmado()
    {
        var loja = await LojaAsync();
        var compra = await EnviarAsync(await CompraAsync(Entrada(loja)));

        await RecusaAsync(await ReceberCompraAsync(compra, Chegou(compra, 0m)), HttpStatusCode.UnprocessableEntity, "itens[0].quantidade");
        await RecusaAsync(await ReceberCompraAsync(compra, Chegou(compra, 21m)), HttpStatusCode.UnprocessableEntity, "itens[0].quantidade");
        Assert.Equal(0m, await SaldoAsync(loja.Wireo));
        var recebida = await RecebidaAsync(compra, 21m, true);

        Assert.Equal(("recebida", 21m), (recebida.Status, Assert.Single(recebida.Itens).Recebido));
    }

    [Fact]
    public async Task custo_atualizado()
    {
        var loja = await LojaAsync();
        // 20 unidades por R$ 40,00: R$ 2,00 cada.
        var compra = await EnviarAsync(await CompraAsync(new(loja.Fornecedor, null, null, [new(loja.Wireo, 2m, 40m)])));

        await RecebidaAsync(compra, 5m);

        var insumo = (await loja.Papeleiro.GetFromJsonAsync<InsumoResposta>($"/api/v1/insumos/{loja.Wireo}"))!;
        Assert.Equal((2m, 2m, 2), (insumo.CustoUnitario, Assert.Single(insumo.Fornecedores).UltimoCusto, insumo.Versao));
        Assert.Equal((5m, 2m), await _api.NoBancoAsync(async b =>
        {
            var m = await b.MovimentosEstoque.SingleAsync();
            return (m.Quantidade, m.CustoUnitario);
        }));
    }

    [Fact]
    public async Task custo_do_pedido_antigo_igual()
    {
        var loja = await LojaAsync();
        var pedido = await PedidoAsync(loja, 2);
        Task<List<decimal>> CustosAsync() => _api.NoBancoAsync(b => b.ItemConsumos.Where(c => c.InsumoId == loja.Wireo)
            .Select(c => c.CustoUnitario).ToListAsync());
        var antes = await CustosAsync();

        await RecebidaAsync(await EnviarAsync(await CompraAsync(new(loja.Fornecedor, null, null, [new(loja.Wireo, 1m, 90m, [new(pedido.Id, 2m)])]))), 10m);

        Assert.Equal([1.5m], antes);
        Assert.Equal(antes, await CustosAsync());
    }

    [Fact]
    public async Task unidade_com_movimento_422()
    {
        var loja = await LojaAsync();
        Task<HttpResponseMessage> TrocarAsync(Guid insumo, string nome, string unidade, int versao) =>
            loja.Papeleiro.PatchAsJsonAsync($"/api/v1/insumos/{insumo}", new { nome, unidade, custoUnitario = 1.5m, versao });
        // Só em rascunho já trava: o item está na unidade antiga.
        await CompraAsync(Entrada(loja));

        await RecusaAsync(await TrocarAsync(loja.Wireo, "Wire-o", "m", 1), HttpStatusCode.UnprocessableEntity, "unidade");
        await RecusaAsync(await TrocarAsync(loja.Wireo, "Wire-o", "un", 1), HttpStatusCode.OK);
        await RecusaAsync(await TrocarAsync(loja.Ilhos, "Ilhós", "g", 1), HttpStatusCode.OK);
    }
}
