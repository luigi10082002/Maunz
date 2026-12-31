using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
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

/// <summary>Painel (CA140 e CA141) e relatório de vendas (CA142).</summary>
[Collection(BancoColecao.Nome)]
public sealed class PainelTestes(BancoFixture banco, ITestOutputHelper saida) : IAsyncLifetime
{
    private const string Pedidos = "/api/v1/pedidos";
    private const string Painel = "/api/v1/painel";
    private const string Vendas = "/api/v1/relatorios/vendas";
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
    public async Task cliente_403() =>
        Assert.Equal(HttpStatusCode.Forbidden, (await Com("cliente").GetAsync(Painel)).StatusCode);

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

        // A mediana de cinco: uma pausa solta da máquina do CI não reprova, e o limite do CA141 fica o mesmo.
        var tempos = new List<long>();
        for (var i = 0; i < 5; i++)
        {
            var relogio = Stopwatch.StartNew();
            await PainelAsync();
            tempos.Add(relogio.ElapsedMilliseconds);
        }
        tempos.Sort();
        saida.WriteLine($"painel com 5000 pedidos: {string.Join(", ", tempos)} ms");
        Assert.True(tempos[2] <= 500, $"{string.Join(", ", tempos)} ms");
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
    [InlineData("de=2027-01-01&ate=2027-01-31&agrupar=ano", "agrupar")]
    public async Task periodo_invalido_422(string consulta, string campo)
    {
        var resposta = await _papeleiro.GetAsync($"{Vendas}?{consulta}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Contains($"\"{campo}\"", await resposta.Content.ReadAsStringAsync());
        // 366 dias cabem.
        Assert.Empty((await VendasAsync("de=2027-01-01&ate=2028-01-01")).Linhas);
    }

    [Fact]
    public async Task estoque_403()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Com("estoque").GetAsync($"{Vendas}?de=2027-01-01&ate=2027-01-31")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Com("financeiro").GetAsync($"{Vendas}?de=2027-01-01&ate=2027-01-31")).StatusCode);
    }
}
