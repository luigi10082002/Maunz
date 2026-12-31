using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Compras.Entrega;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>Lista de compras (CA120, CA121).</summary>
public sealed partial class ComprasTestes
{
    private const string Pedidos = "/api/v1/pedidos";

    /// <summary>Cada peça azul gasta 1 wire-o, 2 ilhoses e o elástico da fórmula. O wire-o vem da Norte em caixas de 10.</summary>
    private sealed record Loja(Guid Cliente, CenarioDePedido Modelo, Guid Wireo, Guid Ilhos, Guid Elastico, Guid Fornecedor, HttpClient Papeleiro);

    private async Task<Loja> LojaAsync()
    {
        var modelo = await CenarioDePedido.SemearAsync(_api);
        var papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        return await _api.NoBancoAsync(async b =>
        {
            var agora = DateTimeOffset.UtcNow;
            var cliente = new Cliente("Ana Souza", "ana@exemplo.com", null, null, null, null, agora);
            var wireo = new Insumo("Wire-o", UnidadeMedida.Un, 1.5m, 4m, null, agora);
            var ilhos = new Insumo("Ilhós", UnidadeMedida.Un, 0.25m, 0m, null, agora);
            var elastico = new Insumo("Elástico", UnidadeMedida.M, 0.8m, 0m, null, agora);
            var fornecedor = new Fornecedor("Norte", null, null, null, null, 5, "à vista", null, agora);
            var ficha = await b.Set<FichaTecnica>().SingleAsync(f => f.ModeloId == modelo.Modelo);
            b.AddRange(cliente, wireo, ilhos, elastico, fornecedor,
                new InsumoFornecedor(wireo.Id, fornecedor.Id, null, null, true, 10m),
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, wireo.Id, OrigemConsumo.Base, null, TipoConsumo.Fixo, 1m, null),
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, elastico.Id, OrigemConsumo.Base, null, TipoConsumo.Formula, null, CorteElastico.Nome),
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, ilhos.Id, OrigemConsumo.Opcao, modelo.Azul, TipoConsumo.Fixo, 2m, null));
            await b.SaveChangesAsync();
            return new Loja(cliente.Id, modelo, wireo.Id, ilhos.Id, elastico.Id, fornecedor.Id, papeleiro);
        });
    }

    /// <summary>Pedido aceito (aguardando sinal) e, se pedido, levado direto no banco à situação.</summary>
    private async Task<PedidoResposta> PedidoAsync(Loja loja, int pecas, string? situacao = "sinal_pago")
    {
        var novo = await CenarioDePedido.LerAsync<PedidoResposta>(await loja.Papeleiro.PostAsJsonAsync(Pedidos, new PedidoEntrada(loja.Cliente)), HttpStatusCode.Created);
        var comItens = await CenarioDePedido.LerAsync<PedidoResposta>(await loja.Papeleiro.PutAsJsonAsync($"{Pedidos}/{novo.Id}/itens",
            new ItensEntrada([loja.Modelo.Item(pecas)], novo.Versao)));
        var enviado = await CenarioDePedido.LerAsync<PedidoResposta>(await loja.Papeleiro.PostAsJsonAsync($"{Pedidos}/{novo.Id}/envio",
            new EnvioEntrada(true, comItens.Total, comItens.Versao)));
        var aceito = await CenarioDePedido.LerAsync<PedidoResposta>(await loja.Papeleiro.PostAsJsonAsync($"{Pedidos}/{novo.Id}/aceite",
            new AceiteEntrada(15, enviado.Versao)));
        if (situacao is null) return aceito;
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE pedido SET status = {situacao}::status_pedido WHERE id = {novo.Id}"));
        return (await loja.Papeleiro.GetFromJsonAsync<PedidoResposta>($"{Pedidos}/{novo.Id}"))!;
    }

    private async Task<NecessidadesResposta> NecessidadesAsync(string consulta = "") =>
        await CenarioDePedido.LerAsync<NecessidadesResposta>(await _estoque.GetAsync($"/api/v1/compras/necessidades{consulta}"));

    private static NecessidadeResposta Linha(NecessidadesResposta lista, Guid insumo) =>
        Assert.Single(lista.Fornecedores.SelectMany(f => f.Insumos).Concat(lista.SemFornecedor), x => x.InsumoId == insumo);

    [Fact]
    public async Task soma_por_insumo()
    {
        var loja = await LojaAsync();
        var um = await PedidoAsync(loja, 2);
        var dois = await PedidoAsync(loja, 3, "em_producao");

        var lista = await NecessidadesAsync();

        var fornecedor = Assert.Single(lista.Fornecedores);
        Assert.Equal((loja.Fornecedor, "Norte", 5, "à vista"), (fornecedor.FornecedorId, fornecedor.Nome, fornecedor.PrazoEntregaDias, fornecedor.CondicaoPagamento));
        var wireo = Linha(lista, loja.Wireo);
        Assert.Equal((5m, 5m), (wireo.Consumo, wireo.Necessidade));
        Assert.Equal([(um.Id, 2m), (dois.Id, 3m)], wireo.Pedidos.Select(p => (p.PedidoId, p.Quantidade)));
        Assert.Equal(10m, Linha(lista, loja.Ilhos).Consumo);
        Assert.Empty(lista.Previsao);
        Assert.Empty(lista.ItensSemConsumo);
    }

    [Fact]
    public async Task aguardando_so_previsao()
    {
        var loja = await LojaAsync();
        await PedidoAsync(loja, 2);
        await PedidoAsync(loja, 3);
        await PedidoAsync(loja, 7, null);

        var lista = await NecessidadesAsync();

        Assert.Equal(5m, Linha(lista, loja.Wireo).Necessidade);
        Assert.Equal(2, Linha(lista, loja.Wireo).Pedidos.Count);
        Assert.Equal(7m, Assert.Single(lista.Previsao, p => p.InsumoId == loja.Wireo).Quantidade);
    }

    [Fact]
    public async Task cancelado_fora()
    {
        var loja = await LojaAsync();
        var pedido = await PedidoAsync(loja, 2, null);
        await CenarioDePedido.LerAsync<CancelamentoResposta>(await loja.Papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/cancelamento",
            new CancelamentoEntrada("Desistiu", pedido.Versao, Direto: true)));
        await PedidoAsync(loja, 4, "pronto");

        var lista = await NecessidadesAsync();

        Assert.Empty(lista.Fornecedores);
        Assert.Empty(lista.SemFornecedor);
        Assert.Empty(lista.Previsao);
    }

    [Fact]
    public async Task versao_vigente_apos_alteracao()
    {
        var loja = await LojaAsync();
        var pedido = await PedidoAsync(loja, 2);
        var aberta = await CenarioDePedido.LerAsync<SolicitacaoResposta>(await loja.Papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/solicitacoes",
            new SolicitacaoEntrada("Trocar a capa", pedido.Versao)), HttpStatusCode.Created);
        var proposta = await CenarioDePedido.LerAsync<SolicitacaoResposta>(await loja.Papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{aberta.Id}/resposta",
            new RespostaEntrada("aceitar", null, pedido.Total + 10m, null, aberta.VersaoPedido)));
        await CenarioDePedido.LerAsync<SolicitacaoResposta>(await loja.Papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{aberta.Id}/confirmacao",
            new ConfirmacaoEntrada(true, proposta.VersaoPedido)));
        // As duas versões têm consumo gravado; só a vigente conta.
        Assert.Equal(2, await _api.NoBancoAsync(b => b.ItemConsumos.CountAsync(c => c.InsumoId == loja.Wireo)));

        Assert.Equal(2m, Linha(await NecessidadesAsync(), loja.Wireo).Consumo);
    }

    [Fact]
    public async Task desconta_saldo_e_transito()
    {
        var loja = await LojaAsync();
        await PedidoAsync(loja, 20);
        await _api.NoBancoAsync(async b =>
        {
            var agora = DateTimeOffset.UtcNow;
            // Enviada em parte recebida (chegaram 4 de 10) conta o resto; rascunho e cancelada, não.
            foreach (var (status, quantidade) in new[] { (StatusCompra.RecebidaParcial, 10m), (StatusCompra.Rascunho, 100m), (StatusCompra.Cancelada, 100m) })
            {
                var compra = new Compra(loja.Fornecedor, null, null, null, agora);
                b.Add(compra);
                b.Entry(compra).Property(c => c.Status).CurrentValue = status;
                await b.SaveChangesAsync();
                var item = new CompraItem(compra.Id, loja.Wireo, 1m, quantidade, 1m);
                b.Add(item);
                await b.SaveChangesAsync();
                if (status == StatusCompra.RecebidaParcial)
                    b.Add(new MovimentoEstoque(loja.Wireo, TipoMovimento.EntradaCompra, 4m, 1m, null, item.Id, null, null, agora));
            }
            return await b.SaveChangesAsync();
        });

        var wireo = Linha(await NecessidadesAsync(), loja.Wireo);

        Assert.Equal((20m, 4m, 6m, 10m), (wireo.Consumo, wireo.Saldo, wireo.AReceber, wireo.Necessidade));
        Assert.Equal((1m, 10m), (wireo.Embalagens, wireo.QuantidadeComprar));
    }

    [Fact]
    public async Task arredonda_embalagem()
    {
        var loja = await LojaAsync();
        await PedidoAsync(loja, 11);

        var wireo = Linha(await NecessidadesAsync(), loja.Wireo);

        Assert.Equal((11m, 10m, 2m, 20m), (wireo.Necessidade, wireo.QuantidadePorEmbalagem, wireo.Embalagens, wireo.QuantidadeComprar));
        Assert.Equal(1m, Necessidade.Embalagens(0.001m, 10m));
        Assert.Equal(3m, Necessidade.Embalagens(7.5m, 2.5m));
    }

    [Fact]
    public async Task com_minimo()
    {
        var loja = await LojaAsync();

        // Sem pedido, só o mínimo (4 wire-o) entra, e só quando pedido.
        Assert.Empty((await NecessidadesAsync()).Fornecedores);
        var parado = Linha(await NecessidadesAsync("?incluirMinimo=true"), loja.Wireo);
        Assert.Equal((0m, 4m, 4m), (parado.Consumo, parado.EstoqueMinimo, parado.Necessidade));

        await PedidoAsync(loja, 8);
        Assert.Equal(8m, Linha(await NecessidadesAsync(), loja.Wireo).Necessidade);
        var com = Linha(await NecessidadesAsync("?incluirMinimo=true"), loja.Wireo);
        Assert.Equal((12m, 2m), (com.Necessidade, com.Embalagens));
    }

    [Fact]
    public async Task insumo_sem_fornecedor_listado()
    {
        var loja = await LojaAsync();
        await PedidoAsync(loja, 2);

        var lista = await NecessidadesAsync();

        Assert.Equal(new[] { loja.Elastico, loja.Ilhos }, lista.SemFornecedor.Select(x => x.InsumoId));
        var ilhos = Linha(lista, loja.Ilhos);
        Assert.Null(ilhos.Embalagens);
        Assert.Null(ilhos.QuantidadePorEmbalagem);
        Assert.Equal(4m, ilhos.QuantidadeComprar);
    }

    [Fact]
    public async Task cliente_403()
    {
        var cliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Ana", "ana@exemplo.com", "cliente"));

        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.GetAsync("/api/v1/compras/necessidades")).StatusCode);
    }
}
