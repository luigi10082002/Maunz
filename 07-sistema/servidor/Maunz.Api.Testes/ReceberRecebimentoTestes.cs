using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>Registro do recebimento e aceite dos termos (S5 P2): CA33, CA36, CA38, CA104, CA105, CA106 e parte do CA44.</summary>
[Collection(BancoColecao.Nome)]
public sealed partial class ReceberRecebimentoTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/pedidos";
    private const int Prazo = 10;
    private static readonly DateTimeOffset Dia20 = new(2027, 1, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Vinte = new(2027, 1, 20);
    private readonly Relogio _relogio = new();
    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!;
    private CenarioDePedido _cenario = null!;
    private Guid _cliente;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync(), _relogio);
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        _cenario = await CenarioDePedido.SemearAsync(_api);
        _cliente = await NovoClienteAsync("Ana", "ana@exemplo.com");
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private sealed class Relogio : TimeProvider
    {
        public DateTimeOffset Fixo { get; set; } = Dia20;
        public override DateTimeOffset GetUtcNow() => Fixo;
    }

    private Task<Guid> NovoClienteAsync(string nome, string email) => _api.NoBancoAsync(async b =>
    {
        var cliente = new Cliente(nome, email, null, null, null, null, Dia20);
        b.Add(cliente);
        await b.SaveChangesAsync();
        return cliente.Id;
    });

    private HttpClient Pessoa(string email, Guid? sub = null) =>
        _api.ClienteCom(GeradorDeToken.GerarCliente(sub ?? Guid.NewGuid(), email, email));

    private static Task<T> LerAsync<T>(HttpResponseMessage resposta, HttpStatusCode esperado = HttpStatusCode.OK) =>
        CenarioDePedido.LerAsync<T>(resposta, esperado);

    /// <summary>Uma peça de R$ 80,00, aceita com 10 dias de prazo.</summary>
    private async Task<Guid> AceitoAsync(decimal? percentual = null, bool termos = true)
    {
        if (percentual is { } p)
            await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE papelaria SET percentual_sinal = {p}"));
        var pedido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(_cliente, Itens: [_cenario.Item()])),
            HttpStatusCode.Created);
        pedido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/envio", new EnvioEntrada(true, pedido.Total, pedido.Versao)));
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/aceite", new AceiteEntrada(Prazo, pedido.Versao)));
        if (termos) await LerAsync<TermosResposta>(await TermosAsync(_papeleiro, pedido.Id));
        return pedido.Id;
    }

    private static Task<HttpResponseMessage> TermosAsync(HttpClient quem, Guid pedido, short versao = 1) =>
        quem.PostAsJsonAsync($"{Rota}/{pedido}/termos/aceite", new AceiteDosTermosEntrada(versao));

    private async Task<CobrancasDoPedidoResposta> CobrancasAsync(Guid pedido) =>
        (await _papeleiro.GetFromJsonAsync<CobrancasDoPedidoResposta>($"{Rota}/{pedido}/cobrancas"))!;

    private async Task<Guid> CobrancaAsync(Guid pedido, string tipo = "sinal") => (await CobrancasAsync(pedido)).Cobrancas.Single(c => c.Tipo == tipo).Id;

    private static RecebimentoEntrada Entrada(decimal valor = 40m, string forma = "pix", int? parcelas = null, DateOnly? em = null, bool confirmar = false) =>
        new(valor, forma, parcelas, em ?? Vinte, confirmar);

    private Task<HttpResponseMessage> ReceberAsync(Guid cobranca, RecebimentoEntrada entrada, string? chave = null, HttpClient? quem = null)
    {
        var pedido = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/cobrancas/{cobranca}/recebimentos") { Content = JsonContent.Create(entrada) };
        if (chave != "") pedido.Headers.Add("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        return (quem ?? _papeleiro).SendAsync(pedido);
    }

    private async Task<CobrancasDoPedidoResposta> RecebidoAsync(Guid cobranca, RecebimentoEntrada entrada) =>
        (await LerAsync<RecebimentoRegistradoResposta>(await ReceberAsync(cobranca, entrada), HttpStatusCode.Created)).Pedido;

    private static async Task<string[]> CamposAsync(HttpResponseMessage resposta)
    {
        Assert.True(resposta.StatusCode == HttpStatusCode.UnprocessableEntity, await resposta.Content.ReadAsStringAsync());
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return [.. doc.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name)];
    }

    private Task<int> RecebimentosAsync() => _api.NoBancoAsync(b => b.Recebimentos.CountAsync());

    private Task<List<string>> AvisosAsync(Guid pedido) => _api.NoBancoAsync(b =>
        b.Notificacoes.Where(n => n.PedidoId == pedido).Select(n => n.Tipo).ToListAsync());

    // CA44: o aceite do próprio cliente, pela rota da tela do pedido, antes ou depois do aceite da papelaria.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task aceite_do_cliente_libera_o_sinal(bool antesDaPapelaria)
    {
        var ana = Pessoa("ana@exemplo.com");
        var pedido = await LerAsync<PedidoResposta>(await ana.PostAsJsonAsync(Rota, new PedidoEntrada(Itens: [_cenario.Item()])), HttpStatusCode.Created);
        pedido = await LerAsync<PedidoResposta>(await ana.PostAsJsonAsync($"{Rota}/{pedido.Id}/envio", new EnvioEntrada(true, pedido.Total, pedido.Versao)));
        async Task AceitarTermosAsync()
        {
            var lidos = (await ana.GetFromJsonAsync<TermosResposta>($"{Rota}/{pedido.Id}/termos"))!;
            Assert.NotNull((await LerAsync<TermosResposta>(await TermosAsync(ana, pedido.Id, lidos.Versao))).AceitoEm);
        }
        if (antesDaPapelaria) await AceitarTermosAsync();
        var enviado = (await ana.GetFromJsonAsync<PedidoResposta>($"{Rota}/{pedido.Id}"))!;
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/aceite", new AceiteEntrada(Prazo, enviado.Versao)));
        if (!antesDaPapelaria) await AceitarTermosAsync();

        var depois = await RecebidoAsync(await CobrancaAsync(pedido.Id), Entrada());

        Assert.Equal("sinal_pago", depois.Situacao);
        var producao = (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{pedido.Id}"))!;
        Assert.Equal("em_producao", (await LerAsync<PedidoResposta>(
            await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/situacao", new SituacaoEntrada("em_producao", producao.Versao)))).Situacao);
    }

    // CA36
    [Fact]
    public async Task repetido_mesmo_resultado()
    {
        var pedido = await AceitoAsync();
        var sinal = await CobrancaAsync(pedido);

        var primeiro = await LerAsync<RecebimentoRegistradoResposta>(await ReceberAsync(sinal, Entrada(), "abc"), HttpStatusCode.Created);
        var segundo = await LerAsync<RecebimentoRegistradoResposta>(await ReceberAsync(sinal, Entrada(), "abc"), HttpStatusCode.Created);

        Assert.Equal(primeiro.Recebimento, segundo.Recebimento);
        Assert.Equal((40m, 40m, "sinal_pago"), (segundo.Pedido.Recebido, segundo.Pedido.APagar, segundo.Pedido.Situacao));
        Assert.Equal(1, await RecebimentosAsync());
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Historicos.CountAsync(h => h.PedidoId == pedido && h.Para == StatusPedido.SinalPago)));
        Assert.Equal(["chaveIdempotencia"], await CamposAsync(await ReceberAsync(sinal, Entrada(), "")));
    }

    // CA36
    [Fact]
    public async Task simultaneo_um_registro()
    {
        var sinal = await CobrancaAsync(await AceitoAsync());

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => ReceberAsync(sinal, Entrada(), "mesma")));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal(1, await RecebimentosAsync());
    }

    // CA36, RN72
    [Fact]
    public async Task chave_com_outro_corpo_409()
    {
        var pedido = await AceitoAsync();
        var sinal = await CobrancaAsync(pedido);
        await LerAsync<RecebimentoRegistradoResposta>(await ReceberAsync(sinal, Entrada(), "abc"), HttpStatusCode.Created);

        Assert.Equal(HttpStatusCode.Conflict, (await ReceberAsync(sinal, Entrada(39m), "abc")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ReceberAsync(await CobrancaAsync(pedido, "saldo"), Entrada(), "abc")).StatusCode);
        var outro = await CobrancaAsync(await AceitoAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await ReceberAsync(outro, Entrada(), "abc")).StatusCode);
        Assert.Equal(1, await RecebimentosAsync());
    }

    // CA38
    [Fact]
    public async Task cartao_3x_um_registro()
    {
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE forma_pagamento SET maximo_parcelas = 3 WHERE forma = 'cartao_credito'"));
        var pedido = await AceitoAsync();

        var depois = await RecebidoAsync(await CobrancaAsync(pedido), Entrada(forma: "cartao_credito", parcelas: 3));

        var recebimento = Assert.Single(depois.Cobrancas.SelectMany(c => c.Recebimentos));
        Assert.Equal(("cartao_credito", (short)3, 40m), (recebimento.Forma, recebimento.Parcelas, recebimento.Valor));
    }

    // CA38
    [Fact]
    public async Task pix_parcelado_422()
    {
        var sinal = await CobrancaAsync(await AceitoAsync());

        Assert.Equal(["parcelas"], await CamposAsync(await ReceberAsync(sinal, Entrada(parcelas: 3))));
        Assert.Equal(0, await RecebimentosAsync());
    }

    // CA38
    [Fact]
    public async Task parcelas_acima_do_maximo_422()
    {
        var sinal = await CobrancaAsync(await AceitoAsync());

        Assert.Equal(["parcelas"], await CamposAsync(await ReceberAsync(sinal, Entrada(forma: "cartao_credito", parcelas: 2))));
        Assert.Equal(["forma", "parcelas", "recebidoEm", "valor"],
            (await CamposAsync(await ReceberAsync(sinal, new RecebimentoEntrada(1.005m, "boleto", 25, null)))).Order());
    }

    // CA38
    [Fact]
    public async Task valor_invalido_422()
    {
        var sinal = await CobrancaAsync(await AceitoAsync());

        foreach (var valor in new[] { 0m, -1m, 10.005m })
            Assert.Equal(["valor"], await CamposAsync(await ReceberAsync(sinal, Entrada(valor))));
        Assert.Equal(0, await RecebimentosAsync());
    }

    [Fact]
    public async Task cobranca_cancelada_409()
    {
        var sinal = await CobrancaAsync(await AceitoAsync());
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE conta_receber SET cancelada_em = now() WHERE id = {sinal}"));

        var resposta = await ReceberAsync(sinal, Entrada());

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal(0, await RecebimentosAsync());
    }

    [Fact]
    public async Task forma_inativa_422()
    {
        var sinal = await CobrancaAsync(await AceitoAsync());
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE forma_pagamento SET ativo = false WHERE forma = 'pix'"));

        Assert.Equal(["forma"], await CamposAsync(await ReceberAsync(sinal, Entrada())));
    }

    // CA33
    [Fact]
    public async Task sinal_pago_define_datas()
    {
        var pedido = await AceitoAsync();
        Assert.All((await CobrancasAsync(pedido)).Cobrancas, c => Assert.Null(c.Vencimento));

        var depois = await RecebidoAsync(await CobrancaAsync(pedido), Entrada());

        var trinta = new DateOnly(2027, 1, 30);
        Assert.Equal(("sinal_pago", trinta), (depois.Situacao, depois.EntregaPrevista!.Value));
        Assert.Equal([(DateOnly?)null, trinta], depois.Cobrancas.Select(c => c.Vencimento));
    }

    [Fact]
    public async Task aviso_ao_cliente_com_conta()
    {
        var pedido = await AceitoAsync(termos: false);
        var ana = Pessoa("ana@exemplo.com");
        await LerAsync<TermosResposta>(await TermosAsync(ana, pedido));

        await RecebidoAsync(await CobrancaAsync(pedido), Entrada());
        await RecebidoAsync(await CobrancaAsync(pedido, "saldo"), Entrada());

        var avisos = await AvisosAsync(pedido);
        Assert.Single(avisos, "sinal_pago");
        Assert.Single(avisos, "recebimento_registrado");
    }

    // RN58: a nova entrega aceita numa solicitação prevalece.
    [Fact]
    public async Task nova_entrega_aceita_prevalece() => await NovaEntregaAsync(new DateOnly(2027, 3, 15), null, new DateOnly(2027, 3, 15));

    // CA145: a entrega combinada anterior ao pagamento não vale; conta pagamento + prazo.
    [Fact]
    public async Task nova_entrega_anterior_ao_pagamento_usa_prazo() =>
        await NovaEntregaAsync(new DateOnly(2027, 1, 22), new DateOnly(2027, 1, 25), new DateOnly(2027, 2, 4));

    private async Task NovaEntregaAsync(DateOnly combinada, DateOnly? pagoEm, DateOnly esperada)
    {
        var pedido = await AceitoAsync();
        var versao = (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{pedido}"))!.Versao;
        var solicitacao = await LerAsync<SolicitacaoResposta>(
            await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido}/solicitacoes", new SolicitacaoEntrada("Adiar", versao)), HttpStatusCode.Created);
        solicitacao = await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{solicitacao.Id}/resposta",
            new RespostaEntrada("aceitar", null, null, combinada, solicitacao.VersaoPedido)));
        await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{solicitacao.Id}/confirmacao",
            new ConfirmacaoEntrada(true, solicitacao.VersaoPedido)));

        if (pagoEm is { } dia) _relogio.Fixo = new DateTimeOffset(dia.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);
        var depois = await RecebidoAsync(await CobrancaAsync(pedido), Entrada(em: pagoEm));

        Assert.Equal(esperada, depois.EntregaPrevista);
        Assert.Equal(esperada, depois.Cobrancas.Single(c => c.Tipo == "saldo").Vencimento);
    }

    // CA33
    [Fact]
    public async Task pagamento_parcial_nao_muda_situacao()
    {
        var pedido = await AceitoAsync();
        var sinal = await CobrancaAsync(pedido);

        var parcial = await RecebidoAsync(sinal, Entrada(15m, confirmar: true));
        Assert.Equal(("aguardando_sinal", (DateOnly?)null, 65m), (parcial.Situacao, parcial.EntregaPrevista, parcial.APagar));

        // O que falta da cobrança não pede confirmação; o prazo conta do pagamento que completou o sinal.
        var resto = await RecebidoAsync(sinal, Entrada(25m, em: Vinte.AddDays(-2)));
        Assert.Equal(("sinal_pago", Vinte.AddDays(Prazo)), (resto.Situacao, resto.EntregaPrevista!.Value));
    }

    // CA33
    [Fact]
    public async Task data_no_fuso_da_papelaria()
    {
        var sinal = await CobrancaAsync(await AceitoAsync());
        _relogio.Fixo = new DateTimeOffset(2027, 1, 21, 1, 30, 0, TimeSpan.Zero); // 22h30 do dia 20 em São Paulo

        Assert.Equal(["recebidoEm"], await CamposAsync(await ReceberAsync(sinal, Entrada(em: Vinte.AddDays(1)))));
        await RecebidoAsync(sinal, Entrada());
    }

    // CA104
    [Fact]
    public async Task diferenca_exige_confirmacao()
    {
        var sinal = await CobrancaAsync(await AceitoAsync());

        Assert.Equal(["confirmarDiferenca"], await CamposAsync(await ReceberAsync(sinal, Entrada(50m))));
        Assert.Equal(0, await RecebimentosAsync());
        await RecebidoAsync(sinal, Entrada(50m, confirmar: true));
    }

    // CA104, RN69
    [Fact]
    public async Task excedente_calculado()
    {
        var pedido = await AceitoAsync();
        var saldo = await CobrancaAsync(pedido, "saldo");

        var tudo = await RecebidoAsync(await CobrancaAsync(pedido), Entrada(90m, confirmar: true));

        Assert.Equal((90m, 0m, 10m, "sinal_pago"), (tudo.Recebido, tudo.APagar, tudo.Excedente, tudo.Situacao));
        // Já pago: nem o valor exato da outra cobrança entra sem confirmação.
        Assert.Equal(["confirmarDiferenca"], await CamposAsync(await ReceberAsync(saldo, Entrada())));
    }

    // CA105, RN70
    [Fact]
    public async Task aceite_sinal_zero()
    {
        var pedido = await AceitoAsync(0m, termos: false);

        var cobrancas = await CobrancasAsync(pedido);

        Assert.Equal(("sinal_pago", Vinte.AddDays(Prazo)), (cobrancas.Situacao, cobrancas.EntregaPrevista!.Value));
        Assert.Equal("saldo", Assert.Single(cobrancas.Cobrancas).Tipo);
        Assert.Equal(2, await _api.NoBancoAsync(b => b.Historicos.CountAsync(h => h.PedidoId == pedido
            && (h.Para == StatusPedido.AguardandoSinal || h.Para == StatusPedido.SinalPago))));
        // Sem sinal, o saldo se recebe sem o aceite dos termos.
        await RecebidoAsync(cobrancas.Cobrancas[0].Id, Entrada(80m));
    }

    // CA105
    [Fact]
    public async Task aceite_sinal_100_sem_saldo()
    {
        var pedido = await AceitoAsync(100m);
        var cobrancas = await CobrancasAsync(pedido);
        Assert.Equal(("sinal", 80m), (Assert.Single(cobrancas.Cobrancas).Tipo, cobrancas.Sinal));

        var depois = await RecebidoAsync(cobrancas.Cobrancas[0].Id, Entrada(80m));

        Assert.Equal(("sinal_pago", 0m), (depois.Situacao, depois.APagar));
    }

    // CA106
    [Fact]
    public async Task dono_200()
    {
        var pedido = await AceitoAsync();

        var cobrancas = await LerAsync<CobrancasDoPedidoResposta>(await Pessoa("ana@exemplo.com").GetAsync($"{Rota}/{pedido}/cobrancas"));

        Assert.Equal(2, cobrancas.Cobrancas.Count);
        var financeiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Fin", "fin@exemplo.com", "financeiro"));
        Assert.Equal(HttpStatusCode.OK, (await financeiro.GetAsync($"{Rota}/{pedido}/cobrancas")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await ReceberAsync(cobrancas.Cobrancas[0].Id, Entrada(), quem: financeiro)).StatusCode);
    }

    // CA106
    [Fact]
    public async Task outro_404()
    {
        var pedido = await AceitoAsync(termos: false);
        await NovoClienteAsync("Bia", "bia@exemplo.com");
        var bia = Pessoa("bia@exemplo.com");

        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync($"{Rota}/{pedido}/cobrancas")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await bia.GetAsync($"{Rota}/{pedido}/termos")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await TermosAsync(bia, pedido)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReceberAsync(Guid.NewGuid(), Entrada())).StatusCode);
    }

    // CA106
    [Fact]
    public async Task cliente_nao_registra_403()
    {
        var sinal = await CobrancaAsync(await AceitoAsync());

        Assert.Equal(HttpStatusCode.Forbidden, (await ReceberAsync(sinal, Entrada(), quem: Pessoa("ana@exemplo.com"))).StatusCode);
        Assert.Equal(0, await RecebimentosAsync());
    }

    // CA44, RN63
    [Fact]
    public async Task recebimento_sem_termos_422()
    {
        var pedido = await AceitoAsync(termos: false);

        Assert.Equal(["termos"], await CamposAsync(await ReceberAsync(await CobrancaAsync(pedido), Entrada())));
        // Nem pela cobrança do saldo: o dinheiro contaria para o sinal (RN69).
        Assert.Equal(["termos"], await CamposAsync(await ReceberAsync(await CobrancaAsync(pedido, "saldo"), Entrada())));
        Assert.Equal(0, await RecebimentosAsync());
    }

    // CA44
    [Fact]
    public async Task papeleiro_aceita_por_cliente_sem_conta()
    {
        var pedido = await AceitoAsync(termos: false);

        var aceite = await LerAsync<TermosResposta>(await TermosAsync(_papeleiro, pedido));

        Assert.Equal((Dia20, (short?)1), (aceite.AceitoEm!.Value, aceite.VersaoAceita));
        await RecebidoAsync(await CobrancaAsync(pedido), Entrada());
    }

    // CA44
    [Fact]
    public async Task aceite_grava_versao()
    {
        var pedido = await AceitoAsync(termos: false);
        var ana = Pessoa("ana@exemplo.com", Guid.NewGuid());
        Assert.Null((await LerAsync<TermosResposta>(await ana.GetAsync($"{Rota}/{pedido}/termos"))).AceitoEm);

        var aceite = await LerAsync<TermosResposta>(await TermosAsync(ana, pedido));
        _relogio.Fixo = Dia20.AddHours(1);
        var repetido = await LerAsync<TermosResposta>(await TermosAsync(ana, pedido));

        Assert.Equal((Dia20, (short?)1), (aceite.AceitoEm!.Value, aceite.VersaoAceita));
        Assert.Equal(aceite, repetido);
    }

    // CA44
    [Fact]
    public async Task versao_mudou_409()
    {
        var pedido = await AceitoAsync(termos: false);
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE papelaria SET versao_termos = 2"));

        Assert.Equal(HttpStatusCode.Conflict, (await TermosAsync(_papeleiro, pedido)).StatusCode);
    }

    // RN63: com conta, quem aceita é o cliente.
    [Fact]
    public async Task papeleiro_nao_aceita_por_cliente_com_conta_409()
    {
        var pedido = await AceitoAsync(termos: false);
        await LerAsync<CobrancasDoPedidoResposta>(await Pessoa("ana@exemplo.com").GetAsync($"{Rota}/{pedido}/cobrancas"));

        Assert.Equal(HttpStatusCode.Conflict, (await TermosAsync(_papeleiro, pedido)).StatusCode);
    }
}
