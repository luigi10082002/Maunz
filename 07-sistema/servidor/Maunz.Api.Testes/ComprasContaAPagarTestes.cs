using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Compras.Entrega;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Pagar.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>A conta a pagar que a compra gera (CA137).</summary>
public sealed partial class ComprasTestes
{
    private Task<List<ContaPagar>> ContasDaCompraAsync(Guid compra) =>
        _api.NoBancoAsync(b => b.ContasPagar.AsNoTracking().Where(c => c.CompraId == compra).ToListAsync());

    [Fact]
    public async Task conta_da_compra()
    {
        var loja = await LojaAsync();
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE fornecedor SET condicao_pagamento = '28 dias' WHERE id = {loja.Fornecedor}"));
        var enviada = await EnviarAsync(await CompraAsync(Entrada(loja)));
        Assert.Empty(await ContasDaCompraAsync(enviada.Id));

        await RecebidaAsync(enviada, 8m);

        var conta = Assert.Single(await ContasDaCompraAsync(enviada.Id));
        Assert.Equal((enviada.Total, Chegada.AddDays(28), (Guid?)loja.Fornecedor, CategoriaDespesa.DeCompras, $"Compra nº {enviada.Numero}"),
            (conta.Valor, conta.Vencimento, conta.FornecedorId, conta.CategoriaId, conta.Descricao));
    }

    [Fact]
    public async Task sem_duplicar()
    {
        var loja = await LojaAsync();
        var parcial = await RecebidaAsync(await EnviarAsync(await CompraAsync(Entrada(loja))), 8m);
        await RecebidaAsync(parcial, 12m);
        Assert.Single(await ContasDaCompraAsync(parcial.Id));
    }

    private async Task CancelarCompraAsync(CompraResposta compra) =>
        await CenarioDePedido.LerAsync<CompraResposta>(await _estoque.PostAsJsonAsync($"{Compras}/{compra.Id}/cancelamento",
            new CompraCancelamentoEntrada("Acabou", compra.Versao)));

    [Fact]
    public async Task compra_cancelada_cancela_aberta()
    {
        var loja = await LojaAsync();
        var enviada = await EnviarAsync(await CompraAsync(Entrada(loja)));
        // Conta sem nada recebido: o recebimento não a criaria, então nasce direto no banco.
        await _api.NoBancoAsync(async b =>
        {
            b.Add(new ContaPagar(loja.Fornecedor, enviada.Id, CategoriaDespesa.DeCompras, "Compra", 1, 1, enviada.Total, Chegada, DateTimeOffset.UtcNow));
            return await b.SaveChangesAsync();
        });

        await CancelarCompraAsync(enviada);

        Assert.NotNull(Assert.Single(await ContasDaCompraAsync(enviada.Id)).CanceladaEm);
    }

    [Fact]
    public async Task compra_parcial_cancelada_fica_com_o_recebido()
    {
        var loja = await LojaAsync();
        var aberta = await RecebidaAsync(await EnviarAsync(await CompraAsync(Entrada(loja))), 8m);
        var paga = await RecebidaAsync(await EnviarAsync(await CompraAsync(Entrada(loja))), 8m);
        var conta = Assert.Single(await ContasDaCompraAsync(paga.Id));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(
            $"INSERT INTO pagamento (conta_id, valor, forma, pago_em, chave_idempotencia) VALUES ({conta.Id}, 1, 'pix', {Chegada}, 'k')"));

        await CancelarCompraAsync(aberta);
        await CancelarCompraAsync(paga);

        var reduzida = Assert.Single(await ContasDaCompraAsync(aberta.Id));
        var item = Assert.Single(aberta.Itens);
        Assert.Equal((Math.Round(aberta.Total * 8m / item.QuantidadeTotal, 2), (DateTimeOffset?)null), (reduzida.Valor, reduzida.CanceladaEm));
        var intacta = Assert.Single(await ContasDaCompraAsync(paga.Id));
        Assert.Equal((paga.Total, (DateTimeOffset?)null), (intacta.Valor, intacta.CanceladaEm));
    }

    // BUG10
    [Fact]
    public async Task condicao_30_60_gera_duas_parcelas()
    {
        var loja = await LojaAsync();
        await CondicaoAsync(loja.Fornecedor, "30/60");
        var compra = await RecebidaAsync(await EnviarAsync(await CompraAsync(Entrada(loja))), 8m);

        var contas = (await ContasDaCompraAsync(compra.Id)).OrderBy(c => c.Parcela).ToList();

        Assert.Equal(2, contas.Count);
        var valores = ContaPagar.Dividir(compra.Total, 2);
        Assert.Equal(compra.Total, contas.Sum(c => c.Valor));
        for (var i = 0; i < 2; i++)
            Assert.Equal(((short)(i + 1), (short)2, valores[i], Chegada.AddDays(30 * (i + 1)), (Guid?)loja.Fornecedor, $"Compra nº {compra.Numero}"),
                (contas[i].Parcela, contas[i].TotalParcelas, contas[i].Valor, contas[i].Vencimento, contas[i].FornecedorId, contas[i].Descricao));
    }

    // BUG10
    [Fact]
    public async Task compra_30_60_parcial_cancelada_corta_da_ultima()
    {
        var loja = await LojaAsync();
        await CondicaoAsync(loja.Fornecedor, "30/60");
        var aberta = await RecebidaAsync(await EnviarAsync(await CompraAsync(Entrada(loja))), 8m);
        var paga = await RecebidaAsync(await EnviarAsync(await CompraAsync(Entrada(loja))), 8m);
        var antes = (await ContasDaCompraAsync(paga.Id)).OrderBy(c => c.Parcela).ToList();
        Assert.Equal(2, antes.Count);
        var primeira = antes[0].Id;
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(
            $"INSERT INTO pagamento (conta_id, valor, forma, pago_em, chave_idempotencia) VALUES ({primeira}, 1, 'pix', {Chegada}, 'k')"));

        await CancelarCompraAsync(aberta);
        await CancelarCompraAsync(paga);

        // Sem pagamento: a soma das ativas é o recebido, e o corte começa pela parcela 2.
        var recebido = Math.Round(aberta.Total * 8m / Assert.Single(aberta.Itens).QuantidadeTotal, 2);
        var contas = (await ContasDaCompraAsync(aberta.Id)).OrderBy(c => c.Parcela).ToList();
        Assert.Equal(recebido, contas.Where(c => c.CanceladaEm is null).Sum(c => c.Valor));
        var naPrimeira = Math.Min(ContaPagar.Dividir(aberta.Total, 2)[0], recebido);
        Assert.Equal((naPrimeira, (DateTimeOffset?)null), (contas[0].Valor, contas[0].CanceladaEm));
        if (recebido == naPrimeira) Assert.NotNull(contas[1].CanceladaEm);
        else Assert.Equal((recebido - naPrimeira, (DateTimeOffset?)null), (contas[1].Valor, contas[1].CanceladaEm));

        // Parcela 1 paga: não muda; a 2 fica com o que falta do recebido, ou é cancelada.
        var depois = (await ContasDaCompraAsync(paga.Id)).OrderBy(c => c.Parcela).ToList();
        Assert.Equal((antes[0].Valor, (DateTimeOffset?)null), (depois[0].Valor, depois[0].CanceladaEm));
        var falta = Math.Round(paga.Total * 8m / Assert.Single(paga.Itens).QuantidadeTotal, 2) - antes[0].Valor;
        if (falta <= 0) Assert.NotNull(depois[1].CanceladaEm);
        else Assert.Equal((Math.Min(falta, antes[1].Valor), (DateTimeOffset?)null), (depois[1].Valor, depois[1].CanceladaEm));
    }

    private Task<int> CondicaoAsync(Guid fornecedor, string condicao) =>
        _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE fornecedor SET condicao_pagamento = {condicao} WHERE id = {fornecedor}"));

    private async Task<(ContaPagar Conta, HttpClient Financeiro, Guid Fornecedor)> ContaDeCompraAsync()
    {
        var loja = await LojaAsync();
        var compra = await RecebidaAsync(await EnviarAsync(await CompraAsync(Entrada(loja))), 8m);
        var financeiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Fia", "fia@exemplo.com", "financeiro"));
        return (Assert.Single(await ContasDaCompraAsync(compra.Id)), financeiro, loja.Fornecedor);
    }

    private static ContaPagarEntrada Edicao(ContaPagar conta, Guid? fornecedor, DateOnly vencimento) =>
        new(conta.CategoriaId, conta.Descricao, conta.Valor, vencimento, fornecedor, Versao: conta.Versao);

    // BUG32
    [Fact]
    public async Task conta_de_compra_nao_troca_fornecedor()
    {
        var (conta, financeiro, fornecedor) = await ContaDeCompraAsync();
        var outro = await _api.NoBancoAsync(async b =>
        {
            var f = new Fornecedor("Sul", null, null, null, null, null, null, null, DateTimeOffset.UtcNow);
            b.Add(f);
            await b.SaveChangesAsync();
            return f.Id;
        });

        foreach (var novo in new Guid?[] { outro, null })
        {
            var resposta = await financeiro.PatchAsJsonAsync($"/api/v1/contas-pagar/{conta.Id}", Edicao(conta, novo, conta.Vencimento));
            var texto = await resposta.Content.ReadAsStringAsync();
            Assert.True(resposta.StatusCode == HttpStatusCode.UnprocessableEntity, $"{(int)resposta.StatusCode}: {texto}");
            using var corpo = JsonDocument.Parse(texto);
            Assert.True(corpo.RootElement.GetProperty("errors").TryGetProperty("fornecedorId", out _), texto);
            var gravada = Assert.Single(await ContasDaCompraAsync(conta.CompraId!.Value));
            Assert.Equal(((Guid?)fornecedor, conta.Versao), (gravada.FornecedorId, gravada.Versao));
        }
    }

    // BUG32
    [Fact]
    public async Task conta_de_compra_edita_mantendo_fornecedor()
    {
        var (conta, financeiro, fornecedor) = await ContaDeCompraAsync();
        var vencimento = conta.Vencimento.AddDays(10);

        var resposta = await financeiro.PatchAsJsonAsync($"/api/v1/contas-pagar/{conta.Id}", Edicao(conta, fornecedor, vencimento));

        Assert.True(resposta.StatusCode == HttpStatusCode.OK, $"{(int)resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        var gravada = Assert.Single(await ContasDaCompraAsync(conta.CompraId!.Value));
        Assert.Equal(((Guid?)fornecedor, vencimento), (gravada.FornecedorId, gravada.Vencimento));
    }
}
