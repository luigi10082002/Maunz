using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Aplicacao;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Maunz.Api.Testes;

/// <summary>Cobranças em aberto, texto dos termos e lembrete do sinal (S5 P5): CA109, CA44 e CA47.</summary>
[Collection(BancoColecao.Nome)]
public sealed class ReceberCobrancasTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/pedidos";
    private const string Lista = "/api/v1/cobrancas";
    private const string Config = "/api/v1/papelaria";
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

    private static Task<T> LerAsync<T>(HttpResponseMessage resposta, HttpStatusCode esperado = HttpStatusCode.OK) =>
        CenarioDePedido.LerAsync<T>(resposta, esperado);

    /// <summary>Uma peça de R$ 80,00 aceita: sinal e saldo de R$ 40,00.</summary>
    private async Task<Guid> AceitoAsync(Guid? cliente = null)
    {
        var pedido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync(Rota,
            new PedidoEntrada(cliente ?? _cliente, Itens: [_cenario.Item()])), HttpStatusCode.Created);
        pedido = await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/envio", new EnvioEntrada(true, pedido.Total, pedido.Versao)));
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido.Id}/aceite", new AceiteEntrada(10, pedido.Versao)));
        return pedido.Id;
    }

    private async Task PagarSinalAsync(Guid pedido, decimal valor = 40m)
    {
        await LerAsync<TermosResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido}/termos/aceite", new AceiteDosTermosEntrada(1)));
        var cobrancas = (await _papeleiro.GetFromJsonAsync<CobrancasDoPedidoResposta>($"{Rota}/{pedido}/cobrancas"))!;
        var envio = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/cobrancas/{cobrancas.Cobrancas.Single(c => c.Tipo == "sinal").Id}/recebimentos")
        {
            Content = JsonContent.Create(new RecebimentoEntrada(valor, "pix", null, Vinte, ConfirmarDiferenca: true)),
        };
        envio.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        await LerAsync<RecebimentoRegistradoResposta>(await _papeleiro.SendAsync(envio), HttpStatusCode.Created);
    }

    private async Task<ListaPaginada<CobrancaNaListaResposta>> ListarAsync(string filtro = "") =>
        await LerAsync<ListaPaginada<CobrancaNaListaResposta>>(await _papeleiro.GetAsync($"{Lista}?{filtro}"));

    // CA109
    [Fact]
    public async Task lista_abertas()
    {
        var pago = await AceitoAsync();
        await PagarSinalAsync(pago);
        var bia = await NovoClienteAsync("Bia", "bia@exemplo.com");
        var aberto = await AceitoAsync(bia);

        var abertas = await ListarAsync("situacao=aberta");
        Assert.Equal(3, abertas.Total);
        Assert.Equal((pago, "saldo", 40m), Assert.Single(abertas.Itens, i => i.PedidoId == pago) is var s ? (s.PedidoId, s.Tipo, s.Falta) : default);
        var paga = Assert.Single((await ListarAsync("situacao=paga")).Itens);
        Assert.Equal((pago, "sinal", "Ana", 0m, "paga"), (paga.PedidoId, paga.Tipo, paga.Cliente, paga.Falta, paga.Situacao));

        Assert.All((await ListarAsync($"clienteId={bia}")).Itens, i => Assert.Equal(aberto, i.PedidoId));
        // O saldo do pago vence em 30/01; as outras cobranças não têm vencimento.
        Assert.Equal(1, (await ListarAsync("vencimentoAte=2027-01-30")).Total);
        Assert.Equal(0, (await ListarAsync("vencimentoAte=2027-01-29")).Total);

        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{aberto}/cancelamento",
            new CancelamentoEntrada("Desistiu", (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{aberto}"))!.Versao, Direto: true)));
        Assert.Equal(2, (await ListarAsync("situacao=cancelada")).Total);
        Assert.Equal(1, (await ListarAsync("situacao=aberta")).Total);

        var invalido = await _papeleiro.GetAsync($"{Lista}?situacao=atrasada&vencimentoAte=30/01/2027&clienteId=x");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, invalido.StatusCode);
        var corpo = await invalido.Content.ReadAsStringAsync();
        Assert.All(["\"situacao\"", "\"vencimentoAte\"", "\"clienteId\""], campo => Assert.Contains(campo, corpo));
    }

    // CA109
    [Fact]
    public async Task lista_vencidas()
    {
        var pedido = await AceitoAsync();
        await PagarSinalAsync(pedido);

        _relogio.Fixo = Dia20.AddDays(10);
        Assert.Equal(0, (await ListarAsync("situacao=vencida")).Total); // vence hoje
        _relogio.Fixo = Dia20.AddDays(11);
        var vencida = Assert.Single((await ListarAsync("situacao=vencida")).Itens);
        Assert.Equal(("saldo", new DateOnly(2027, 1, 30), 40m, "vencida"), (vencida.Tipo, vencida.Vencimento, vencida.Falta, vencida.Situacao));
        Assert.Equal(0, (await ListarAsync("situacao=aberta")).Total);

        // O dia é o de São Paulo (UTC-3): às 02:30Z ainda é 30/01.
        _relogio.Fixo = new(2027, 1, 31, 2, 30, 0, TimeSpan.Zero);
        Assert.Equal(0, (await ListarAsync("situacao=vencida")).Total);
        _relogio.Fixo = new(2027, 1, 31, 3, 30, 0, TimeSpan.Zero);
        Assert.Equal(1, (await ListarAsync("situacao=vencida")).Total);
    }

    // CA109
    [Fact]
    public async Task paginacao_maximo_100()
    {
        await AceitoAsync();

        var tudo = await ListarAsync("tamanho=500");
        Assert.Equal((100, 2, 2), (tudo.Tamanho, tudo.Total, tudo.Itens.Count));
        var segunda = await ListarAsync("tamanho=1&pagina=2");
        Assert.Equal((2, 1, "saldo"), (segunda.Total, segunda.Itens.Count, segunda.Itens[0].Tipo));

        // Fora do limite é ajustado, como nas outras listas.
        foreach (var pagina in new[] { 0, -3 })
        {
            var ajustada = await ListarAsync($"pagina={pagina}&tamanho=0");
            Assert.Equal((1, 1, 2, "sinal"), (ajustada.Pagina, ajustada.Tamanho, ajustada.Total, Assert.Single(ajustada.Itens).Tipo));
        }
    }

    // CA109
    [Fact]
    public async Task cliente_403()
    {
        var ana = _api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "ana@exemplo.com", "Ana"));
        var financeiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Fia", "fia@exemplo.com", "financeiro"));

        Assert.Equal(HttpStatusCode.Unauthorized, (await _api.CreateClient().GetAsync(Lista)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ana.GetAsync(Lista)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await financeiro.GetAsync(Lista)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await financeiro.GetAsync(Config)).StatusCode);
    }

    // CA44, RN63
    [Fact]
    public async Task texto_novo_sobe_versao_e_audita()
    {
        var pedido = await AceitoAsync();
        var p = (await _papeleiro.GetFromJsonAsync<PapelariaResposta>(Config))!;
        PapelariaEntrada Entrada(string? termos, uint versao) =>
            new(p.Nome, p.Telefone, p.PercentualSinal, p.DiasRetencaoFoto, p.AnosRetencaoFinanceiro, p.DiasLembreteSinal, p.TextoConfirmacao,
                versao, p.Fuso, termos);

        var novo = await LerAsync<PapelariaResposta>(await _papeleiro.PatchAsJsonAsync(Config, Entrada("Regra um.\r\nRegra dois.", p.Versao)));
        Assert.Equal(("Regra um.\nRegra dois.", (short)2), (novo.TextoTermos, novo.VersaoTermos));
        // Sem o campo, ou com o mesmo texto, nada muda.
        var igual = await LerAsync<PapelariaResposta>(await _papeleiro.PatchAsJsonAsync(Config, Entrada(null, novo.Versao)));
        igual = await LerAsync<PapelariaResposta>(await _papeleiro.PatchAsJsonAsync(Config, Entrada(" Regra um.\nRegra dois. ", igual.Versao)));
        Assert.Equal((novo.TextoTermos, (short)2), (igual.TextoTermos, igual.VersaoTermos));

        var aceite = await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido}/termos/aceite", new AceiteDosTermosEntrada(1));
        Assert.Equal(HttpStatusCode.Conflict, aceite.StatusCode);
        var lidos = (await _papeleiro.GetFromJsonAsync<TermosResposta>($"{Rota}/{pedido}/termos"))!;
        Assert.Equal((novo.TextoTermos, (short)2), (lidos.Texto, lidos.Versao));

        var auditoria = await _api.NoBancoAsync(b => b.Auditorias.Where(a => a.Tabela == "papelaria").Select(a => a.Alteracoes).SingleAsync());
        Assert.Contains("texto_termos", auditoria);
        Assert.Contains("versao_termos", auditoria);
    }

    // CA44
    [Fact]
    public async Task financeiro_nao_edita_termos_e_vazio_apaga()
    {
        var p = (await _papeleiro.GetFromJsonAsync<PapelariaResposta>(Config))!;
        PapelariaEntrada Entrada(string termos, uint versao) =>
            new(p.Nome, p.Telefone, p.PercentualSinal, p.DiasRetencaoFoto, p.AnosRetencaoFinanceiro, p.DiasLembreteSinal, p.TextoConfirmacao,
                versao, p.Fuso, termos);
        var financeiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Fia", "fia@exemplo.com", "financeiro"));

        Assert.Equal(HttpStatusCode.Forbidden, (await financeiro.PatchAsJsonAsync(Config, Entrada("Outra regra.", p.Versao))).StatusCode);
        var igual = (await _papeleiro.GetFromJsonAsync<PapelariaResposta>(Config))!;
        Assert.Equal((p.TextoTermos, p.VersaoTermos, p.Versao), (igual.TextoTermos, igual.VersaoTermos, igual.Versao));

        var escrito = await LerAsync<PapelariaResposta>(await _papeleiro.PatchAsJsonAsync(Config, Entrada("Regra.", p.Versao)));
        var apagado = await LerAsync<PapelariaResposta>(await _papeleiro.PatchAsJsonAsync(Config, Entrada("", escrito.Versao)));
        Assert.Equal(("", (short)(escrito.VersaoTermos + 1)), (apagado.TextoTermos, apagado.VersaoTermos));
    }

    private async Task<int> LembrarAsync()
    {
        await using var escopo = _api.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<LembreteDeSinal>().GravarAsync(default);
    }

    private Task<List<Guid>> LembretesAsync() => _api.NoBancoAsync(b =>
        b.Notificacoes.Where(n => n.Tipo == LembreteDeSinal.Tipo).Select(n => n.PedidoId!.Value).ToListAsync());

    // CA47
    [Fact]
    public async Task lembrete_apos_N_dias()
    {
        var pedido = await AceitoAsync();

        _relogio.Fixo = Dia20.AddDays(3);
        Assert.Equal(0, await LembrarAsync());
        _relogio.Fixo = Dia20.AddDays(3).AddMinutes(1);
        Assert.Equal(1, await LembrarAsync());

        Assert.Equal([pedido], await LembretesAsync());
        var destino = await _api.NoBancoAsync(b => b.Notificacoes.Where(n => n.Tipo == LembreteDeSinal.Tipo)
            .Join(b.Usuarios, n => n.UsuarioId, u => u.Id, (_, u) => u.Email).SingleAsync());
        Assert.Equal("beto@exemplo.com", destino);
    }

    // CA47
    [Fact]
    public async Task lembrete_nao_repete()
    {
        var segundo = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Caio", "caio@exemplo.com", "papeleiro"));
        (await segundo.GetAsync(Config)).EnsureSuccessStatusCode(); // o primeiro acesso cria o usuário
        var pedido = await AceitoAsync();
        _relogio.Fixo = Dia20.AddDays(4);
        Assert.Equal(1, await LembrarAsync());
        _relogio.Fixo = Dia20.AddDays(30);
        Assert.Equal(0, await LembrarAsync());

        Assert.Equal([pedido, pedido], await LembretesAsync());
        var destinos = await _api.NoBancoAsync(b => b.Notificacoes.Where(n => n.Tipo == LembreteDeSinal.Tipo)
            .Join(b.Usuarios, n => n.UsuarioId, u => u.Id, (_, u) => u.Email).OrderBy(e => e).ToListAsync());
        Assert.Equal(["beto@exemplo.com", "caio@exemplo.com"], destinos);
    }

    // CA47
    [Fact]
    public async Task sem_lembrete_se_pago_ou_cancelado()
    {
        await PagarSinalAsync(await AceitoAsync());
        var cancelado = await AceitoAsync();
        await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{cancelado}/cancelamento",
            new CancelamentoEntrada("Desistiu", (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{cancelado}"))!.Versao, Direto: true)));
        var parcial = await AceitoAsync();
        await PagarSinalAsync(parcial, 10m);

        _relogio.Fixo = Dia20.AddDays(4);
        Assert.Equal(1, await LembrarAsync());

        Assert.Equal([parcial], await LembretesAsync());
    }
}
