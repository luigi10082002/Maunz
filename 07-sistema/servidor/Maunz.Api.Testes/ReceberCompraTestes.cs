using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Compras.Entrega;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Testes.Apoio;

namespace Maunz.Api.Testes;

/// <summary>A compra no cancelamento e na alteração (CA42). Reaproveita o cenário do recebimento.</summary>
public sealed partial class ReceberRecebimentoTestes
{
    /// <summary>Compra enviada de 10 unidades por R$ 30,00, com 5 ligadas ao pedido: R$ 15,00 dele.</summary>
    private async Task<CompraResposta> CompradoAsync(Guid pedido)
    {
        var (insumo, fornecedor) = await _api.NoBancoAsync(async b =>
        {
            var i = new Insumo($"Fita {pedido}", UnidadeMedida.M, 1m, 0m, null, DateTimeOffset.UtcNow);
            var f = new Fornecedor("Norte", null, null, null, null, null, null, null, DateTimeOffset.UtcNow);
            b.AddRange(i, f);
            await b.SaveChangesAsync();
            return (i.Id, f.Id);
        });
        var rascunho = await LerAsync<CompraResposta>(await _papeleiro.PostAsJsonAsync("/api/v1/compras",
            new CompraEntrada(fornecedor, null, null, [new(insumo, 10m, 30m, [new(pedido, 5m)])])), HttpStatusCode.Created);
        return await LerAsync<CompraResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/compras/{rascunho.Id}/envio",
            new CompraEnvioEntrada(rascunho.Versao)));
    }

    private async Task<decimal?> SugeridaAsync(Guid pedido) =>
        (await _papeleiro.GetFromJsonAsync<CobrancasDoPedidoResposta>($"{Rota}/{pedido}/cobrancas"))!.DevolucaoSugerida;

    [Fact]
    public async Task alerta_compra_na_solicitacao()
    {
        var (pedido, _) = await SinalPagoAsync();
        var aberta = await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido}/solicitacoes",
            new SolicitacaoEntrada("Mudar", await VersaoAsync(pedido))), HttpStatusCode.Created);
        Assert.False(aberta.AlertaCompra);

        await CompradoAsync(pedido);

        var equipe = await _papeleiro.GetFromJsonAsync<List<SolicitacaoResposta>>($"{Rota}/{pedido}/solicitacoes");
        Assert.True(Assert.Single(equipe!).AlertaCompra);
        var cliente = await Pessoa("ana@exemplo.com").GetFromJsonAsync<List<SolicitacaoResposta>>($"{Rota}/{pedido}/solicitacoes");
        Assert.Null(Assert.Single(cliente!).AlertaCompra);
    }

    [Fact]
    public async Task sugestao_custo_retido()
    {
        var (pedido, _) = await SinalPagoAsync();
        var compra = await CompradoAsync(pedido);
        await CancelarAsync(pedido);

        Assert.Equal(25m, await SugeridaAsync(pedido));
        // Cancelada a compra sem nada recebido, volta a devolver tudo.
        await LerAsync<CompraResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/compras/{compra.Id}/cancelamento",
            new CompraCancelamentoEntrada("Cliente desistiu", compra.Versao)));
        Assert.Equal(40m, await SugeridaAsync(pedido));
        Assert.Equal(0m, CustoComprado.DoPedido(StatusCompra.Rascunho, 30m, 10m, 0m, 5m, 5m));
        Assert.Equal(6m, CustoComprado.DoPedido(StatusCompra.Cancelada, 30m, 10m, 4m, 5m, 5m));
        // Ligado além do comprado: divide o preço, sem passar dele.
        Assert.Equal(15m, CustoComprado.DoPedido(StatusCompra.Enviada, 30m, 10m, 0m, 10m, 20m));
    }
}
