using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Pagar.Entrega;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>Caixa e fluxo de caixa (CA139).</summary>
[Collection(BancoColecao.Nome)]
public sealed class CaixaTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Pedidos = "/api/v1/pedidos";
    private const string Caixa = "/api/v1/caixa";
    private const string Lancamentos = "/api/v1/caixa/lancamentos";
    private const string Contas = "/api/v1/contas-pagar";
    private static readonly DateOnly Vinte = new(2027, 1, 20);
    private static readonly DateOnly Primeiro = new(2027, 1, 1);

    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!;

    private sealed class Relogio : TimeProvider
    {
        // 01:00 UTC do dia 21 ainda é dia 20 na papelaria.
        public override DateTimeOffset GetUtcNow() => new(2027, 1, 21, 1, 0, 0, TimeSpan.Zero);
    }

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync(), new Relogio());
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private static Task<T> LerAsync<T>(HttpResponseMessage resposta, HttpStatusCode esperado = HttpStatusCode.OK) =>
        CenarioDePedido.LerAsync<T>(resposta, esperado);

    private static async Task RecusaAsync(HttpResponseMessage resposta, HttpStatusCode status, string? campo = null)
    {
        var texto = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.StatusCode == status, $"{(int)resposta.StatusCode}: {texto}");
        if (campo is null) return;
        using var corpo = JsonDocument.Parse(texto);
        Assert.True(corpo.RootElement.GetProperty("errors").TryGetProperty(campo, out _), texto);
    }

    private Task<HttpResponseMessage> EnviarAsync<T>(string rota, T corpo, string? chave = null)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, rota) { Content = JsonContent.Create(corpo) };
        pedido.Headers.Add("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        return _papeleiro.SendAsync(pedido);
    }

    private async Task<LancamentoCaixaResposta> LancarAsync(decimal valor, DateOnly data, string descricao = "Aporte") =>
        await LerAsync<LancamentoCaixaResposta>(await EnviarAsync(Lancamentos, new LancamentoCaixaEntrada(data, valor, descricao)), HttpStatusCode.Created);

    private Task<CaixaResposta> CaixaAsync(string de = "2027-01-01", string ate = "2027-01-31") =>
        _papeleiro.GetFromJsonAsync<CaixaResposta>($"{Caixa}?de={de}&ate={ate}")!;

    /// <summary>Uma peça de R$ 80,00 aceita: sinal e saldo de R$ 40,00; o saldo vence em 30/01.</summary>
    private async Task<Guid> AceitoAsync()
    {
        var cenario = await CenarioDePedido.SemearAsync(_api);
        var cliente = await _api.NoBancoAsync(async b =>
        {
            var ana = new Cliente("Ana", "ana@exemplo.com", null, null, null, null, DateTimeOffset.UtcNow);
            b.Add(ana);
            await b.SaveChangesAsync();
            return ana.Id;
        });
        var pedido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync(Pedidos,
            new PedidoEntrada(cliente, Itens: [cenario.Item()])), HttpStatusCode.Created);
        pedido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/envio", new EnvioEntrada(true, pedido.Total, pedido.Versao)));
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/aceite", new AceiteEntrada(10, pedido.Versao)));
        return pedido.Id;
    }

    private async Task<Guid> ReceberAsync(Guid pedido, decimal valor)
    {
        await LerAsync<TermosResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido}/termos/aceite", new AceiteDosTermosEntrada(1)));
        var cobrancas = (await _papeleiro.GetFromJsonAsync<CobrancasDoPedidoResposta>($"{Pedidos}/{pedido}/cobrancas"))!;
        var sinal = cobrancas.Cobrancas.Single(c => c.Tipo == "sinal").Id;
        var resposta = await LerAsync<RecebimentoRegistradoResposta>(await EnviarAsync($"/api/v1/cobrancas/{sinal}/recebimentos",
            new RecebimentoEntrada(valor, "pix", null, Vinte, ConfirmarDiferenca: true)), HttpStatusCode.Created);
        return resposta.Recebimento.Id;
    }

    private async Task<Guid> DespesaAsync(decimal valor, DateOnly vencimento) =>
        (await LerAsync<List<ContaPagarResposta>>(await _papeleiro.PostAsJsonAsync(Contas,
            new ContaPagarEntrada(CategoriaDespesa.DeCompras, "Aluguel", valor, vencimento)), HttpStatusCode.Created))[0].Id;

    private async Task<Guid> PagarAsync(Guid conta, decimal valor) =>
        (await LerAsync<PagamentoRegistradoResposta>(await EnviarAsync($"{Contas}/{conta}/pagamentos",
            new PagamentoEntrada(valor, "pix", Vinte)), HttpStatusCode.Created)).Pagamento.Id;

    [Fact]
    public async Task caixa_do_mes()
    {
        var pedido = await AceitoAsync();
        await LancarAsync(1000m, new(2026, 12, 31), "Saldo inicial");
        await LancarAsync(200m, Primeiro);
        await LancarAsync(-50m, new(2027, 1, 10), "Retirada");
        await ReceberAsync(pedido, 40m);
        await PagarAsync(await DespesaAsync(100m, Vinte), 70m);

        var caixa = await CaixaAsync();
        Assert.Equal((1000m, 40m, 70m, 150m, 1120m), (caixa.SaldoAnterior, caixa.Entradas, caixa.Saidas, caixa.Avulsos, caixa.SaldoFinal));
        Assert.Equal(["lancamento", "lancamento", "recebimento", "pagamento"], caixa.Linhas.Select(l => l.Origem));
        Assert.Equal([200m, -50m, 40m, -70m], caixa.Linhas.Select(l => l.Valor));
        Assert.Equal(("Aluguel", "pix"), (caixa.Linhas[^1].Descricao, caixa.Linhas[^1].Forma));
    }

    [Fact]
    public async Task estornado_fora()
    {
        var pedido = await AceitoAsync();
        var recebimento = await ReceberAsync(pedido, 40m);
        var pagamento = await PagarAsync(await DespesaAsync(100m, Vinte), 70m);
        await LerAsync<CobrancasDoPedidoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/recebimentos/{recebimento}/estorno", new EstornoEntrada("Errado")));
        await LerAsync<PagamentoRegistradoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/pagamentos/{pagamento}/estorno", new EstornoEntrada("Errado")));

        var caixa = await CaixaAsync();
        Assert.Equal(0m, caixa.SaldoFinal);
        Assert.Empty(caixa.Linhas);
    }

    [Fact]
    public async Task devolucao_sai()
    {
        var pedido = await AceitoAsync();
        await ReceberAsync(pedido, 40m);
        var versao = (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Pedidos}/{pedido}"))!.Versao;
        await LerAsync<CancelamentoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido}/cancelamento",
            new CancelamentoEntrada("Desistiu", versao, Direto: true)));
        await LerAsync<DevolucaoRegistradaResposta>(await EnviarAsync($"{Pedidos}/{pedido}/devolucoes",
            new ValorDevolvidoEntrada(15m, "pix", Vinte, "desistencia_antes_compra", null, "Desistiu")), HttpStatusCode.Created);

        var caixa = await CaixaAsync();
        Assert.Equal((40m, 15m, 25m), (caixa.Entradas, caixa.Saidas, caixa.SaldoFinal));
        Assert.Equal(-15m, Assert.Single(caixa.Linhas, l => l.Origem == "devolucao").Valor);
    }

    [Fact]
    public async Task limites_de_data()
    {
        foreach (var (valor, data) in new[] { (1m, new DateOnly(2026, 12, 31)), (2m, Primeiro), (4m, new(2027, 1, 10)), (8m, new(2027, 1, 11)) })
            await LancarAsync(valor, data);

        var caixa = await CaixaAsync("2027-01-01", "2027-01-10");
        Assert.Equal((1m, 6m, 7m), (caixa.SaldoAnterior, caixa.Avulsos, caixa.SaldoFinal));
        Assert.Equal(2m, Assert.Single((await CaixaAsync("2027-01-01", "2027-01-01")).Linhas).Valor);
        // Hoje é o dia da papelaria, não o de UTC.
        await RecusaAsync(await EnviarAsync(Lancamentos, new LancamentoCaixaEntrada(new(2027, 1, 21), 1m, "x")),
            HttpStatusCode.UnprocessableEntity, "data");
    }

    [Fact]
    public async Task periodo_acima_de_366_422()
    {
        await CaixaAsync("2027-01-01", "2028-01-01");
        foreach (var (consulta, campo) in new[]
        {
            ("?de=2027-01-01&ate=2028-01-02", "ate"), ("?de=2027-01-02&ate=2027-01-01", "ate"), ("?ate=2027-01-01", "de"),
            ("?de=2027-01-01&ate=31/01/2027", "ate"), ("/fluxo?ate=2027-01-19", "ate"), ("/fluxo?ate=2028-01-21", "ate"), ("/fluxo", "ate"),
        })
            await RecusaAsync(await _papeleiro.GetAsync(Caixa + consulta), HttpStatusCode.UnprocessableEntity, campo);
    }

    [Fact]
    public async Task fluxo_previsto_com_abertas()
    {
        var pedido = await AceitoAsync();
        await LancarAsync(500m, Primeiro, "Saldo inicial");
        await PagarAsync(await DespesaAsync(100m, new(2027, 1, 5)), 40m); // vencida: conta hoje
        await DespesaAsync(200m, new(2027, 1, 30));
        await DespesaAsync(999m, new(2027, 3, 1)); // depois de ate
        Task<FluxoDeCaixaResposta> FluxoAsync() => _papeleiro.GetFromJsonAsync<FluxoDeCaixaResposta>($"{Caixa}/fluxo?ate=2027-01-31")!;

        // Antes do sinal, as duas cobranças não têm vencimento: ficam fora dos saldos.
        var antes = await FluxoAsync();
        Assert.Equal((Vinte, 460m, 80m, 200m), (antes.Hoje, antes.SaldoAtual, antes.SemVencimento, antes.SaldoFinal));

        // Sinal pago: o saldo de 40 passa a vencer em 30/01.
        await ReceberAsync(pedido, 40m);
        var fluxo = await FluxoAsync();
        Assert.Equal((500m, 0m, 280m), (fluxo.SaldoAtual, fluxo.SemVencimento, fluxo.SaldoFinal));
        Assert.Equal([new DiaDoFluxoResposta(Vinte, 0m, 60m, 440m), new(new(2027, 1, 30), 40m, 200m, 280m)], fluxo.Dias);
    }

    [Fact]
    public async Task lancamento_idempotente()
    {
        var entrada = new LancamentoCaixaEntrada(Primeiro, 100m, "Saldo inicial", CategoriaDespesa.DeCompras);
        var primeiro = await LerAsync<LancamentoCaixaResposta>(await EnviarAsync(Lancamentos, entrada, "c1"), HttpStatusCode.Created);
        var segundo = await LerAsync<LancamentoCaixaResposta>(await EnviarAsync(Lancamentos, entrada, "c1"), HttpStatusCode.Created);
        Assert.Equal(primeiro, segundo);
        await RecusaAsync(await EnviarAsync(Lancamentos, entrada with { Valor = 101m }, "c1"), HttpStatusCode.Conflict);
        Assert.Single((await CaixaAsync()).Linhas);

        await RecusaAsync(await _papeleiro.PostAsJsonAsync(Lancamentos, entrada), HttpStatusCode.UnprocessableEntity, "chaveIdempotencia");
        foreach (var (invalida, campo) in new (LancamentoCaixaEntrada, string)[]
        {
            (entrada with { Valor = 0m }, "valor"), (entrada with { Valor = 1.001m }, "valor"), (entrada with { Data = null }, "data"),
            (entrada with { Descricao = " " }, "descricao"), (entrada with { CategoriaId = Guid.NewGuid() }, "categoriaId"),
        })
            await RecusaAsync(await EnviarAsync(Lancamentos, invalida), HttpStatusCode.UnprocessableEntity, campo);
    }

    [Fact]
    public async Task estorno_de_lancamento()
    {
        var errado = await LancarAsync(-30m, Primeiro, "Retirada");
        var estorno = new LancamentoCaixaEntrada(Descricao: "Lançada a mais", EstornaId: errado.Id);
        var feito = await LerAsync<LancamentoCaixaResposta>(await EnviarAsync(Lancamentos, estorno, "e1"), HttpStatusCode.Created);
        Assert.Equal((Primeiro, 30m, (Guid?)errado.Id), (feito.Data, feito.Valor, feito.EstornaId));
        Assert.Equal(feito, await LerAsync<LancamentoCaixaResposta>(await EnviarAsync(Lancamentos, estorno, "e1"), HttpStatusCode.Created));

        await RecusaAsync(await EnviarAsync(Lancamentos, estorno), HttpStatusCode.Conflict);
        await RecusaAsync(await EnviarAsync(Lancamentos, estorno with { EstornaId = feito.Id }), HttpStatusCode.UnprocessableEntity, "estornaId");
        await RecusaAsync(await EnviarAsync(Lancamentos, estorno with { EstornaId = Guid.NewGuid() }), HttpStatusCode.UnprocessableEntity, "estornaId");
        await RecusaAsync(await EnviarAsync(Lancamentos, estorno with { Valor = 1m }), HttpStatusCode.UnprocessableEntity, "valor");

        var caixa = await CaixaAsync();
        Assert.Equal(0m, caixa.SaldoFinal);
        Assert.Empty(caixa.Linhas);
        Assert.Equal(2, await _api.NoBancoAsync(b => b.LancamentosCaixa.CountAsync()));
    }
}
