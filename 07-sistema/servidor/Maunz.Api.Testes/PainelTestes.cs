using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Estoque.Entrega;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Pagar.Entrega;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Producao.Entrega;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Modulos.Relatorios.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Xunit.Abstractions;

namespace Maunz.Api.Testes;

/// <summary>Painel (CA140 e CA141), relatório de vendas (CA142), pedidos, consumo e CSV (CA143).</summary>
public sealed class PainelTestes(BancoFixture banco, ITestOutputHelper saida) : IAsyncLifetime, IClassFixture<BancoFixture>
{
    private const string Pedidos = "/api/v1/pedidos";
    private const string Painel = "/api/v1/painel";
    private const string Vendas = "/api/v1/relatorios/vendas";
    private const string DoPeriodo = "/api/v1/relatorios/pedidos";
    private const string Consumo = "/api/v1/relatorios/consumo";
    private const string Janeiro = "de=2027-01-01&ate=2027-01-31";
    private static readonly DateOnly Vinte = new(2027, 1, 20);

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
        _papeleiro = Com("papeleiro");
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private HttpClient Com(params string[] papeis) =>
        _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", $"{Guid.NewGuid():N}@exemplo.com", papeis));

    private static Task<T> LerAsync<T>(HttpResponseMessage resposta, HttpStatusCode esperado = HttpStatusCode.OK) =>
        CenarioDePedido.LerAsync<T>(resposta, esperado);

    private Task<PainelResposta> PainelAsync(HttpClient? quem = null) => (quem ?? _papeleiro).GetFromJsonAsync<PainelResposta>(Painel)!;

    private Task<Guid> ClienteAsync() => _api.NoBancoAsync(async b =>
    {
        var ana = new Cliente("Ana", null, "11999990000", null, null, null, DateTimeOffset.UtcNow);
        b.Add(ana);
        await b.SaveChangesAsync();
        return ana.Id;
    });

    private async Task<PedidoResposta> EnviadoAsync(CenarioDePedido cenario, Guid cliente, int quantidade = 1)
    {
        var pedido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync(Pedidos,
            new PedidoEntrada(cliente, Itens: [cenario.Item(quantidade)])), HttpStatusCode.Created);
        return await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/envio", new EnvioEntrada(true, pedido.Total, pedido.Versao)));
    }

    /// <summary>Peça de R$ 80,00: sinal e saldo de R$ 40,00.</summary>
    private async Task<Guid> AceitoAsync(CenarioDePedido cenario, Guid cliente, int quantidade = 1)
    {
        var pedido = await EnviadoAsync(cenario, cliente, quantidade);
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/aceite", new AceiteEntrada(10, pedido.Versao)));
        return pedido.Id;
    }

    private async Task<HttpResponseMessage> ComChaveAsync<T>(string rota, T corpo)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, rota) { Content = JsonContent.Create(corpo) };
        pedido.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await _papeleiro.SendAsync(pedido);
    }

    private async Task<Guid> PagarSinalAsync(Guid pedido)
    {
        await LerAsync<TermosResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido}/termos/aceite", new AceiteDosTermosEntrada(1)));
        var cobrancas = (await _papeleiro.GetFromJsonAsync<CobrancasDoPedidoResposta>($"{Pedidos}/{pedido}/cobrancas"))!;
        var sinal = cobrancas.Cobrancas.Single(c => c.Tipo == "sinal");
        return (await LerAsync<RecebimentoRegistradoResposta>(await ComChaveAsync($"/api/v1/cobrancas/{sinal.Id}/recebimentos",
            new RecebimentoEntrada(sinal.Valor, "pix", null, Vinte, ConfirmarDiferenca: true)), HttpStatusCode.Created)).Recebimento.Id;
    }

    /// <summary>Datas que as rotas não deixam escolher: entrega e aceite.</summary>
    private Task SqlAsync(FormattableString sql) => _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(sql));

    [Fact]
    public async Task numeros_batem_com_cenario()
    {
        var cenario = await CenarioDePedido.SemearAsync(_api);
        var cliente = await ClienteAsync();

        var atrasado = await AceitoAsync(cenario, cliente);
        await PagarSinalAsync(atrasado);
        var proximo = await AceitoAsync(cenario, cliente, 2);
        await PagarSinalAsync(proximo);
        var doMesPassado = await AceitoAsync(cenario, cliente);
        var cancelado = await AceitoAsync(cenario, cliente);
        await EnviadoAsync(cenario, cliente);
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync(Pedidos, new PedidoEntrada(cliente)), HttpStatusCode.Created);

        await SqlAsync($"UPDATE pedido SET entrega_prevista = '2027-01-19' WHERE id = {atrasado}");
        await SqlAsync($"UPDATE pedido SET entrega_prevista = '2027-01-27' WHERE id = {proximo}");
        // 02:00 UTC do dia 1º ainda é dezembro na papelaria.
        await SqlAsync($"UPDATE pedido SET fechado_em = '2027-01-01T02:00:00Z' WHERE id = {doMesPassado}");
        await SqlAsync($"UPDATE conta_receber SET vencimento = '2027-01-10' WHERE pedido_id = {doMesPassado}");

        var versao = (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Pedidos}/{cancelado}"))!.Versao;
        await LerAsync<CancelamentoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{cancelado}/cancelamento",
            new CancelamentoEntrada("Desistiu", versao, Direto: true)));
        versao = (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Pedidos}/{proximo}"))!.Versao;
        await LerAsync<CancelamentoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{proximo}/cancelamento",
            new CancelamentoEntrada("Pensando", versao)));

        var contas = await LerAsync<List<ContaPagarResposta>>(await _papeleiro.PostAsJsonAsync("/api/v1/contas-pagar",
            new ContaPagarEntrada(CategoriaDespesa.DeCompras, "Aluguel", 100m, new(2027, 1, 5))), HttpStatusCode.Created);
        await LerAsync<PagamentoRegistradoResposta>(await ComChaveAsync($"/api/v1/contas-pagar/{contas[0].Id}/pagamentos",
            new PagamentoEntrada(30m, "pix", Vinte)), HttpStatusCode.Created);
        await LerAsync<List<ContaPagarResposta>>(await _papeleiro.PostAsJsonAsync("/api/v1/contas-pagar",
            new ContaPagarEntrada(CategoriaDespesa.DeCompras, "Luz", 50m, new(2027, 2, 5))), HttpStatusCode.Created);
        await LerAsync<InsumoResposta>(await _papeleiro.PostAsJsonAsync("/api/v1/insumos", new InsumoEntrada("Arame", "un", 1m, 5m)),
            HttpStatusCode.Created);

        var painel = await PainelAsync();
        Assert.Equal(Vinte, painel.Hoje);

        var lista = (await _papeleiro.GetFromJsonAsync<ListaPaginada<PedidoResumo>>($"{Pedidos}?tamanho=100"))!;
        Assert.Equal(lista.Total, painel.Pedidos!.PorSituacao.Sum(s => s.Quantidade));
        foreach (var situacao in painel.Pedidos.PorSituacao)
            Assert.Equal(lista.Itens.Count(p => p.Situacao == situacao.Situacao), situacao.Quantidade);
        Assert.Equal((1, 1), (painel.Pedidos.AAvaliar, painel.Pedidos.SolicitacoesAbertas));

        var fila = (await _papeleiro.GetFromJsonAsync<ListaPaginada<PedidoNaFilaResposta>>("/api/v1/producao?tamanho=100"))!;
        Assert.Equal((fila.Itens.Count(p => p.Atrasado), 1, 7), (painel.Entregas!.Atrasadas, painel.Entregas.Proximas, painel.Entregas.Dias));
        Assert.Equal(1, painel.Entregas.Atrasadas);

        async Task<List<CobrancaNaListaResposta>> CobrancasAsync(string situacao) =>
            [.. (await _papeleiro.GetFromJsonAsync<ListaPaginada<CobrancaNaListaResposta>>($"/api/v1/cobrancas?tamanho=100&situacao={situacao}"))!.Itens];
        var vencidas = await CobrancasAsync("vencida");
        var abertas = (await CobrancasAsync("aberta")).Concat(vencidas).ToList();
        Assert.Equal(new EmAbertoDoPainelResposta(abertas.Count, abertas.Sum(c => c.Falta), vencidas.Count, vencidas.Sum(c => c.Falta)), painel.AReceber);
        Assert.Equal(2, vencidas.Count);

        var aPagar = (await _papeleiro.GetFromJsonAsync<ListaPaginada<ContaPagarResposta>>("/api/v1/contas-pagar?situacao=aberta&tamanho=100"))!;
        Assert.Equal(new EmAbertoDoPainelResposta(aPagar.Total, 120m, 1, 70m), painel.APagar);
        Assert.Equal(2, aPagar.Total);

        var baixos = (await _papeleiro.GetFromJsonAsync<ListaPaginada<Modulos.Estoque.Entrega.SaldoResposta>>("/api/v1/estoque?baixo=true"))!;
        Assert.Equal(baixos.Total, painel.EstoqueBaixo);
        Assert.Equal(1, painel.EstoqueBaixo);

        // R$ 80 do atrasado e R$ 160 do próximo; o cancelado e o de dezembro ficam fora.
        Assert.Equal(new VendasDoPainelResposta(new(2027, 1, 1), 2, 240m, 0, 0m), painel.Vendas);

        await SqlAsync($"UPDATE pedido SET status = 'entregue', entregue_em = '2027-01-15T12:00:00Z' WHERE id = {doMesPassado}");
        Assert.Equal(new VendasDoPainelResposta(new(2027, 1, 1), 2, 240m, 1, 80m), (await PainelAsync()).Vendas);

        // A lista que cada número abre tem os mesmos pedidos que ele conta.
        async Task<int> RecorteAsync(string recorte) =>
            (await _papeleiro.GetFromJsonAsync<ListaPaginada<PedidoResumo>>($"{Pedidos}?recorte={recorte}"))!.Total;
        Assert.Equal((1, 2, 1),
            (await RecorteAsync("com_solicitacao"), await RecorteAsync("vendidos_no_mes"), await RecorteAsync("entregues_no_mes")));
    }

    [Fact]
    public async Task banco_vazio_zeros()
    {
        var painel = await PainelAsync();
        Assert.Equal(Enum.GetValues<Modulos.Pedidos.Dominio.StatusPedido>().Length, painel.Pedidos!.PorSituacao.Count);
        Assert.All(painel.Pedidos.PorSituacao, s => Assert.Equal(0, s.Quantidade));
        Assert.Equal((0, 0, 0), (painel.Pedidos.AAvaliar, painel.Pedidos.SolicitacoesAbertas, painel.EstoqueBaixo));
        Assert.Equal(new EntregasDoPainelResposta(0, 0, 7), painel.Entregas);
        Assert.Equal(new EmAbertoDoPainelResposta(0, 0m, 0, 0m), painel.AReceber);
        Assert.Equal(new EmAbertoDoPainelResposta(0, 0m, 0, 0m), painel.APagar);
        Assert.Equal(new VendasDoPainelResposta(new(2027, 1, 1), 0, 0m, 0, 0m), painel.Vendas);
    }

    [Fact]
    public async Task blocos_por_papel()
    {
        // Na ordem: pedidos, entregas, a receber, a pagar, estoque baixo e vendas.
        async Task<string> BlocosAsync(params string[] papeis)
        {
            var p = await PainelAsync(Com(papeis));
            object?[] blocos = [p.Pedidos, p.Entregas, p.AReceber, p.APagar, p.EstoqueBaixo, p.Vendas];
            return string.Concat(blocos.Select(x => x is null ? '-' : 'x'));
        }

        Assert.Equal("xxxxxx", await BlocosAsync("papeleiro"));
        Assert.Equal("--xx-x", await BlocosAsync("financeiro"));
        Assert.Equal("----x-", await BlocosAsync("estoque"));
        Assert.Equal("--xxxx", await BlocosAsync("financeiro", "estoque"));
    }

    [Fact]
    public async Task recorte_desconhecido_422() =>
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _papeleiro.GetAsync("/api/v1/pedidos?recorte=outro")).StatusCode);

    [Fact]
    public async Task cliente_403() =>
        Assert.Equal(HttpStatusCode.Forbidden, (await Com("cliente").GetAsync(Painel)).StatusCode);

    [Trait("Categoria", "Desempenho")]
    [Fact]
    public async Task painel_volume()
    {
        var cenario = await CenarioDePedido.SemearAsync(_api);
        var molde = await AceitoAsync(cenario, await ClienteAsync());
        await PagarSinalAsync(molde);
        // Mais 4999 cópias do pedido com sinal pago, por SQL: cada uma com versão, duas cobranças e o recebimento do sinal.
        // Metade fica na fila, um quarto entregue e um quarto aguardando o sinal.
        await SqlAsync($"""
            CREATE TEMP TABLE copia AS SELECT n, gen_random_uuid() AS pedido, gen_random_uuid() AS versao, gen_random_uuid() AS sinal
              FROM generate_series(2, 5000) n;
            INSERT INTO pedido OVERRIDING SYSTEM VALUE
              SELECT r.* FROM copia, pedido p, LATERAL jsonb_populate_record(p, jsonb_build_object('id', copia.pedido, 'numero', n + 1000,
                'versao_vigente_id', NULL,
                'status', CASE n % 4 WHEN 0 THEN 'entregue' WHEN 1 THEN 'aguardando_sinal' ELSE 'sinal_pago' END,
                'entregue_em', CASE WHEN n % 4 = 0 THEN p.fechado_em END,
                'fechado_em', p.fechado_em - make_interval(days => n % 365))) r
              WHERE p.id = {molde};
            INSERT INTO pedido_versao
              SELECT r.* FROM copia, pedido_versao v, LATERAL jsonb_populate_record(v,
                jsonb_build_object('id', copia.versao, 'pedido_id', copia.pedido)) r
              WHERE v.pedido_id = {molde};
            UPDATE pedido SET versao_vigente_id = copia.versao FROM copia WHERE pedido.id = copia.pedido;
            INSERT INTO conta_receber
              SELECT r.* FROM copia, conta_receber c, LATERAL jsonb_populate_record(c, jsonb_build_object(
                'id', CASE WHEN c.tipo = 'sinal' THEN copia.sinal ELSE gen_random_uuid() END, 'pedido_id', copia.pedido)) r
              WHERE c.pedido_id = {molde};
            INSERT INTO recebimento
              SELECT r.* FROM copia, recebimento x JOIN conta_receber c ON c.id = x.conta_id, LATERAL jsonb_populate_record(x,
                jsonb_build_object('id', gen_random_uuid(), 'conta_id', copia.sinal, 'chave_idempotencia', 'v' || n)) r
              WHERE c.pedido_id = {molde} AND copia.n % 4 <> 1;
            DROP TABLE copia;
            ANALYZE;
            """);

        var painel = await PainelAsync(); // aquece
        Assert.Equal(5000, painel.Pedidos!.PorSituacao.Sum(s => s.Quantidade));
        Assert.True(painel.AReceber!.Quantidade > 4000);
        await PainelAsync();
        await PainelAsync();

        var tempos = new List<long>();
        for (var i = 0; i < 20; i++)
        {
            var relogio = Stopwatch.StartNew();
            await PainelAsync();
            tempos.Add(relogio.ElapsedMilliseconds);
        }
        tempos.Sort();
        var mediana = (tempos[9] + tempos[10]) / 2.0;
        var p95 = tempos[18];
        var medida = $"painel com 5000 pedidos: mediana {mediana} ms, p95 {p95} ms; amostras: {string.Join(", ", tempos)} ms";
        saida.WriteLine(medida);
        Assert.True(mediana <= 500, medida); // CA141
        Assert.True(p95 <= 500, medida); // RNF05
    }

    private Task<VendasResposta> VendasAsync(string consulta = "de=2027-01-01&ate=2027-01-31") =>
        _papeleiro.GetFromJsonAsync<VendasResposta>($"{Vendas}?{consulta}")!;

    /// <summary>Cada peça consome 2 un de um insumo de R$ 3,50: R$ 7,00 de custo.</summary>
    private async Task<(CenarioDePedido Cenario, Guid Insumo)> ComFichaAsync()
    {
        var cenario = await CenarioDePedido.SemearAsync(_api);
        var insumo = await LerAsync<InsumoResposta>(await _papeleiro.PostAsJsonAsync("/api/v1/insumos", new InsumoEntrada("Arame", "un", 3.5m, 0m)),
            HttpStatusCode.Created);
        await _api.NoBancoAsync(async b =>
        {
            var ficha = await b.Fichas.SingleAsync(f => f.ModeloId == cenario.Modelo);
            b.Add(new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, insumo.Id, OrigemConsumo.Base, null, TipoConsumo.Fixo, 2m, null));
            return await b.SaveChangesAsync();
        });
        return (cenario, insumo.Id);
    }

    private Task FecharEmAsync(Guid pedido, string instante) =>
        SqlAsync($"UPDATE pedido SET fechado_em = {DateTimeOffset.Parse(instante, CultureInfo.InvariantCulture)} WHERE id = {pedido}");

    [Fact]
    public async Task vendas_do_mes_no_fuso()
    {
        var (cenario, _) = await ComFichaAsync();
        var cliente = await ClienteAsync();
        // 02:00 UTC do dia 1º ainda é o último dia do mês anterior na papelaria.
        await FecharEmAsync(await AceitoAsync(cenario, cliente), "2027-01-01T02:00:00Z");
        await FecharEmAsync(await AceitoAsync(cenario, cliente, 2), "2027-01-01T03:00:00Z");
        await FecharEmAsync(await AceitoAsync(cenario, cliente), "2027-02-01T02:00:00Z");
        await FecharEmAsync(await AceitoAsync(cenario, cliente), "2027-02-01T03:00:00Z");

        var vendas = await VendasAsync();
        Assert.Equal((2, 3, 240m, 21m, 219m), (vendas.Pedidos, vendas.Pecas, vendas.Total, vendas.Custo, vendas.Margem));
        Assert.Equal(
        [
            new LinhaDeVendasResposta(new(2027, 1, 1), null, null, 1, 2, 160m, 14m, 146m),
            new LinhaDeVendasResposta(new(2027, 1, 31), null, null, 1, 1, 80m, 7m, 73m),
        ], vendas.Linhas);
        // A semana começa na segunda: 01/01/2027 é sexta, e 31/01, domingo.
        var semanas = (await VendasAsync("de=2027-01-01&ate=2027-01-31&agrupar=semana")).Linhas;
        Assert.Equal([new DateOnly(2026, 12, 28), new(2027, 1, 25)], semanas.Select(l => l.Periodo!.Value));
        var meses = (await VendasAsync("de=2026-12-01&ate=2027-02-28&agrupar=mes")).Linhas;
        Assert.Equal([(new DateOnly(2026, 12, 1), 80m), (new(2027, 1, 1), 240m), (new(2027, 2, 1), 80m)], meses.Select(l => (l.Periodo!.Value, l.Total)));

        // Por modelo, o ajuste de preço vem à parte, e a soma continua o total.
        var pedido = await EnviadoAsync(cenario, cliente);
        pedido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/devolucao",
            new DevolucaoEntrada("Desconto", pedido.Versao, -5m)));
        pedido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/envio",
            new EnvioEntrada(true, pedido.Total, pedido.Versao)));
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/aceite", new AceiteEntrada(10, pedido.Versao)));
        await FecharEmAsync(pedido.Id, "2027-01-10T12:00:00Z");
        var porModelo = await VendasAsync("de=2027-01-01&ate=2027-01-31&agrupar=modelo");
        Assert.Equal(
        [
            new LinhaDeVendasResposta(null, cenario.Modelo, "A5", 3, 4, 320m, 28m, 292m),
            new LinhaDeVendasResposta(null, null, "Ajuste de preço", 1, 0, -5m, 0m, -5m),
        ], porModelo.Linhas);
        Assert.Equal((3, 315m), (porModelo.Pedidos, porModelo.Total));
    }

    [Fact]
    public async Task cancelado_fora()
    {
        var (cenario, _) = await ComFichaAsync();
        var cliente = await ClienteAsync();
        await AceitoAsync(cenario, cliente);
        var cancelado = await AceitoAsync(cenario, cliente, 2);
        var versao = (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Pedidos}/{cancelado}"))!.Versao;
        await LerAsync<CancelamentoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{cancelado}/cancelamento",
            new CancelamentoEntrada("Desistiu", versao, Direto: true)));
        await EnviadoAsync(cenario, cliente); // sem aceite, ainda não é venda

        var vendas = await VendasAsync();
        Assert.Equal((1, 1, 80m, 7m), (vendas.Pedidos, vendas.Pecas, vendas.Total, vendas.Custo));
    }

    [Fact]
    public async Task custo_do_aceite()
    {
        var (cenario, insumo) = await ComFichaAsync();
        var cliente = await ClienteAsync();
        await AceitoAsync(cenario, cliente);
        await SqlAsync($"UPDATE insumo SET custo_unitario = 10 WHERE id = {insumo}");

        var vendas = await VendasAsync();
        Assert.Equal((7m, 73m), (vendas.Custo, vendas.Margem));
        // O aceite seguinte já grava o custo novo.
        await AceitoAsync(cenario, cliente);
        Assert.Equal(27m, (await VendasAsync()).Custo);
    }

    [Fact]
    public async Task estorno_nao_altera_venda()
    {
        var (cenario, _) = await ComFichaAsync();
        var recebimento = await PagarSinalAsync(await AceitoAsync(cenario, await ClienteAsync()));
        var antes = await VendasAsync();

        await LerAsync<RecebimentoRegistradoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/recebimentos/{recebimento}/estorno",
            new EstornoEntrada("Lançado errado")));

        var depois = await VendasAsync();
        Assert.Equal((antes.Pedidos, antes.Total, antes.Custo, antes.Margem), (depois.Pedidos, depois.Total, depois.Custo, depois.Margem));
        Assert.Equal(80m, depois.Total);
    }

    [Fact]
    public async Task vendas_bate_com_o_painel()
    {
        var (cenario, _) = await ComFichaAsync();
        var cliente = await ClienteAsync();
        await AceitoAsync(cenario, cliente);
        await AceitoAsync(cenario, cliente, 3);
        await FecharEmAsync(await AceitoAsync(cenario, cliente), "2026-12-15T12:00:00Z");

        var painel = (await PainelAsync()).Vendas!;
        Assert.Equal(2, painel.Quantidade);
        foreach (var agrupar in new[] { "dia", "semana", "mes", "modelo" })
        {
            var vendas = await VendasAsync($"de=2027-01-01&ate=2027-01-31&agrupar={agrupar}");
            Assert.Equal((painel.Quantidade, painel.Total), (vendas.Pedidos, vendas.Total));
            Assert.Equal((vendas.Total, vendas.Custo, vendas.Margem),
                (vendas.Linhas.Sum(l => l.Total), vendas.Linhas.Sum(l => l.Custo), vendas.Linhas.Sum(l => l.Margem)));
        }
    }

    [Theory]
    [InlineData("", "de")]
    [InlineData("de=2027-01-01", "ate")]
    [InlineData("de=01/01/2027&ate=2027-01-31", "de")]
    [InlineData("de=2027-01-31&ate=2027-01-01", "ate")]
    [InlineData("de=2027-01-01&ate=2028-01-02", "ate")]
    [InlineData("de=2027-01-01&ate=2027-01-31&formato=pdf", "formato")]
    [InlineData("de=2027-01-01&ate=2027-01-31&agrupar=ano", "agrupar", Vendas)]
    [InlineData("de=2027-01-01&ate=2027-01-31&situacao=perdido", "situacao", DoPeriodo)]
    public async Task periodo_invalido_422(string consulta, string campo, string? soEm = null)
    {
        foreach (var rota in soEm is null ? [Vendas, DoPeriodo, Consumo] : new[] { soEm })
        {
            var resposta = await _papeleiro.GetAsync($"{rota}?{consulta}");
            Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
            Assert.Contains($"\"{campo}\"", await resposta.Content.ReadAsStringAsync());
            // 366 dias cabem.
            Assert.Equal(HttpStatusCode.OK, (await _papeleiro.GetAsync($"{rota}?de=2027-01-01&ate=2028-01-01")).StatusCode);
        }
    }

    private Task CriarEmAsync(Guid pedido, string instante) =>
        SqlAsync($"UPDATE pedido SET criado_em = {DateTimeOffset.Parse(instante, CultureInfo.InvariantCulture)} WHERE id = {pedido}");

    /// <summary>Entregue por SQL: a data da entrega e a prometida as rotas não deixam escolher.</summary>
    private Task EntregarAsync(Guid pedido, string instante, DateOnly prometida) => SqlAsync(
        $"UPDATE pedido SET status = 'entregue', entregue_em = {DateTimeOffset.Parse(instante, CultureInfo.InvariantCulture)}, entrega_prevista = {prometida} WHERE id = {pedido}");

    [Fact]
    public async Task relatorio_pedidos_alteracoes_e_prazo()
    {
        var (cenario, _) = await ComFichaAsync();
        var cliente = await ClienteAsync();
        var noDia = await AceitoAsync(cenario, cliente);
        var depois = await AceitoAsync(cenario, cliente, 2);
        var alterado = await AceitoAsync(cenario, cliente);
        var rascunho = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync(Pedidos, new PedidoEntrada(cliente)), HttpStatusCode.Created);
        var antigo = await AceitoAsync(cenario, cliente);
        foreach (var id in new[] { noDia, depois, alterado, rascunho.Id }) await CriarEmAsync(id, "2027-01-05T12:00:00Z");
        await CriarEmAsync(antigo, "2027-01-01T02:00:00Z"); // ainda dezembro na papelaria
        await SqlAsync($"""
            INSERT INTO solicitacao (id, pedido_id, versao_base_id, tipo, status, descricao, resposta, criado_em)
            SELECT gen_random_uuid(), id, versao_vigente_id, 'alteracao', 'negada', 'Outra cor', 'Sem estoque', now() FROM pedido, generate_series(1, 2)
            WHERE id = {alterado}
            """);
        // 02:00 UTC do dia 11 ainda é dia 10 na papelaria.
        await EntregarAsync(noDia, "2027-01-11T02:00:00Z", new(2027, 1, 10));
        await EntregarAsync(depois, "2027-01-11T12:00:00Z", new(2027, 1, 10));

        var relatorio = (await _papeleiro.GetFromJsonAsync<PedidosDoPeriodoResposta>($"{DoPeriodo}?{Janeiro}"))!;
        Assert.Equal((4, 0.67m, 50m), (relatorio.Quantidade, relatorio.MediaDeAlteracoes, relatorio.PercentualNoPrazo));
        Assert.Equal(
        [
            ("entregue", 80m, 0, (bool?)true),
            ("entregue", 160m, 0, false),
            ("aguardando_sinal", 80m, 2, null),
            ("rascunho", 0m, 0, null),
        ], relatorio.Linhas.Select(l => (l.Situacao, l.Total ?? 0, l.Alteracoes, l.NoPrazo)));
        Assert.Equal(new DateOnly(2027, 1, 10), relatorio.Linhas[0].EntregueEm);

        var entregues = (await _papeleiro.GetFromJsonAsync<PedidosDoPeriodoResposta>($"{DoPeriodo}?{Janeiro}&situacao=entregue"))!;
        Assert.Equal((2, 0m, 50m), (entregues.Quantidade, entregues.MediaDeAlteracoes, entregues.PercentualNoPrazo));
    }

    [Fact]
    public async Task consumo_do_periodo()
    {
        var (cenario, insumo) = await ComFichaAsync();
        var producao = await AceitoAsync(cenario, await ClienteAsync(), 3);
        await PagarSinalAsync(producao);
        var versao = (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Pedidos}/{producao}"))!.Versao;
        // Entrada direta no livro: saldo não importa ao relatório.
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Pedidos}/{producao}/situacao", new SituacaoEntrada("em_producao", versao)));
        await SqlAsync($"""
            INSERT INTO movimento_estoque (id, insumo_id, tipo, quantidade, custo_unitario, observacao, criado_em) VALUES
            (gen_random_uuid(), {insumo}, 'sobra', 100, 4, 'Teste', '2027-01-02T12:00:00Z'),
            (gen_random_uuid(), {insumo}, 'perda', -1.5, 4, 'Teste', '2027-01-20T12:00:00Z'),
            (gen_random_uuid(), {insumo}, 'saida_manual', -9, 4, 'Teste', '2027-01-20T12:00:00Z'),
            (gen_random_uuid(), {insumo}, 'perda', -7, 4, 'Teste', '2026-12-20T12:00:00Z')
            """);
        var estornada = await LerAsync<MovimentoResposta>(await ComChaveAsync($"/api/v1/estoque/{insumo}/movimentos",
            new MovimentoEntrada("perda", 5m, "Molhou")), HttpStatusCode.Created);
        await LerAsync<MovimentoResposta>(await ComChaveAsync($"/api/v1/estoque/movimentos/{estornada.Id}/estorno",
            new EstornoDeMovimentoEntrada("Lançado errado")), HttpStatusCode.Created);

        var consumo = (await Com("estoque").GetFromJsonAsync<ConsumoResposta>($"{Consumo}?{Janeiro}"))!;
        Assert.Equal(new LinhaDeConsumoResposta(insumo, "Arame", "un", 6m, 1.5m, 21m, 6m, 27m), Assert.Single(consumo.Linhas));
        Assert.Equal((21m, 6m, 27m), (consumo.CustoProducao, consumo.CustoPerda, consumo.Custo));
    }

    private async Task<string> CsvAsync(string rota)
    {
        var resposta = await _papeleiro.GetAsync($"{rota}&formato=csv");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("text/csv", resposta.Content.Headers.ContentType!.MediaType);
        Assert.EndsWith("_2027-01-01_2027-01-31.csv", resposta.Content.Headers.ContentDisposition!.FileName);
        var bytes = await resposta.Content.ReadAsByteArrayAsync();
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
        return System.Text.Encoding.UTF8.GetString(bytes[3..]);
    }

    [Fact]
    public async Task csv_utf8_com_separador_ptbr()
    {
        var (cenario, _) = await ComFichaAsync();
        await AceitoAsync(cenario, await ClienteAsync());

        Assert.Equal("Período;Pedidos;Peças;Total;Custo;Margem\r\n20/01/2027;1;1;80,00;7,00;73,00\r\n", await CsvAsync($"{Vendas}?{Janeiro}"));
        Assert.StartsWith("Pedido;Criado em;Situação;Total;", await CsvAsync($"{DoPeriodo}?{Janeiro}"));
        Assert.StartsWith("Insumo;Unidade;Produção;Perda;", await CsvAsync($"{Consumo}?{Janeiro}"));
    }

    [Fact]
    public async Task csv_situacao_em_portugues()
    {
        var (cenario, _) = await ComFichaAsync();
        var pedido = await AceitoAsync(cenario, await ClienteAsync());
        await CriarEmAsync(pedido, "2027-01-05T12:00:00Z");

        var csv = await CsvAsync($"{DoPeriodo}?{Janeiro}&situacao=aguardando_sinal");
        Assert.Contains(";05/01/2027;Aguardando sinal;80,00;", csv);
    }

    [Theory]
    [InlineData("=1+1", "'=1+1")]
    [InlineData("+55", "'+55")]
    [InlineData("-2", "'-2")]
    [InlineData("@SOMA(A1)", "'@SOMA(A1)")]
    [InlineData("=HYPERLINK(\"x\";\"y\")", "\"'=HYPERLINK(\"\"x\"\";\"\"y\"\")\"")]
    public async Task csv_neutraliza_formula(string nome, string celula)
    {
        var (_, insumo) = await ComFichaAsync();
        await SqlAsync($"UPDATE insumo SET nome = {nome} WHERE id = {insumo}");
        await SqlAsync($"INSERT INTO movimento_estoque (id, insumo_id, tipo, quantidade, custo_unitario, observacao, criado_em) VALUES (gen_random_uuid(), {insumo}, 'perda', -1, 2, 'Teste', '2027-01-20T12:00:00Z')");

        Assert.Contains($"\r\n{celula};un;0,00;1,00;0,00;2,00;2,00\r\n", await CsvAsync($"{Consumo}?{Janeiro}"));
    }

    [Fact]
    public async Task csv_sem_dado_pessoal()
    {
        var (cenario, _) = await ComFichaAsync();
        await PagarSinalAsync(await AceitoAsync(cenario, await ClienteAsync()));

        foreach (var rota in new[] { Vendas, DoPeriodo, Consumo })
        {
            var csv = await CsvAsync($"{rota}?{Janeiro}");
            Assert.DoesNotContain("Ana", csv);
            Assert.DoesNotContain("11999990000", csv);
            Assert.DoesNotContain("@", csv);
        }
    }

    [Fact]
    public async Task cliente_403_nos_relatorios()
    {
        foreach (var rota in new[] { Vendas, DoPeriodo, Consumo })
            Assert.Equal(HttpStatusCode.Forbidden, (await Com("cliente").GetAsync($"{rota}?{Janeiro}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Com("estoque").GetAsync($"{DoPeriodo}?{Janeiro}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Com("financeiro").GetAsync($"{Consumo}?{Janeiro}")).StatusCode);
    }

    [Fact]
    public async Task estoque_403()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Com("estoque").GetAsync($"{Vendas}?de=2027-01-01&ate=2027-01-31")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Com("financeiro").GetAsync($"{Vendas}?de=2027-01-01&ate=2027-01-31")).StatusCode);
    }
}
