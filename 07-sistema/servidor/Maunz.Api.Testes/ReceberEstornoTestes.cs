using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Producao.Entrega;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>Estorno e devolução (S5 P3): CA41, CA42, CA43, CA107 e CA108. Reaproveita o cenário do recebimento.</summary>
public sealed partial class ReceberRecebimentoTestes
{
    private async Task<Guid> ReceberDeAsync(Guid cobranca, RecebimentoEntrada entrada) =>
        (await LerAsync<RecebimentoRegistradoResposta>(await ReceberAsync(cobranca, entrada), HttpStatusCode.Created)).Recebimento.Id;

    /// <summary>Pedido de R$ 80,00 com o sinal de R$ 40,00 pago.</summary>
    private async Task<(Guid Pedido, Guid Recebimento)> SinalPagoAsync()
    {
        var pedido = await AceitoAsync();
        return (pedido, await ReceberDeAsync(await CobrancaAsync(pedido), Entrada()));
    }

    private Task<HttpResponseMessage> EstornarAsync(Guid recebimento, string? motivo = "Lançado errado") =>
        _papeleiro.PostAsJsonAsync($"/api/v1/recebimentos/{recebimento}/estorno", new EstornoEntrada(motivo));

    private Task<HttpResponseMessage> DevolverAsync(Guid pedido, ValorDevolvidoEntrada entrada, string? chave = null, HttpClient? quem = null)
    {
        var envio = new HttpRequestMessage(HttpMethod.Post, $"{Rota}/{pedido}/devolucoes") { Content = JsonContent.Create(entrada) };
        envio.Headers.Add("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        return (quem ?? _papeleiro).SendAsync(envio);
    }

    private static ValorDevolvidoEntrada Devolucao(decimal valor, string causa = "desistencia_antes_compra", decimal? custo = null, string? motivo = "Desistiu") =>
        new(valor, "pix", Vinte, causa, custo, motivo);

    private async Task<CobrancasDoPedidoResposta> DevolvidoAsync(Guid pedido, ValorDevolvidoEntrada entrada) =>
        (await LerAsync<DevolucaoRegistradaResposta>(await DevolverAsync(pedido, entrada), HttpStatusCode.Created)).Pedido;

    private async Task<int> VersaoAsync(Guid pedido) => (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{pedido}"))!.Versao;

    private async Task CancelarAsync(Guid pedido) =>
        await LerAsync<CancelamentoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido}/cancelamento",
            new CancelamentoEntrada("Desistiu", await VersaoAsync(pedido), Direto: true)));

    private async Task MudarTotalAsync(Guid pedido, decimal total)
    {
        var solicitacao = await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido}/solicitacoes",
            new SolicitacaoEntrada("Mudar", await VersaoAsync(pedido))), HttpStatusCode.Created);
        solicitacao = await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{solicitacao.Id}/resposta",
            new RespostaEntrada("aceitar", null, total, null, solicitacao.VersaoPedido)));
        await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{solicitacao.Id}/confirmacao",
            new ConfirmacaoEntrada(true, solicitacao.VersaoPedido)));
    }

    private Task<int> DevolucoesAsync() => _api.NoBancoAsync(b => b.Devolucoes.CountAsync());

    // CA107, RN71
    [Fact]
    public async Task estorno_volta_situacao()
    {
        var (pedido, recebimento) = await SinalPagoAsync();

        var estornado = await LerAsync<RecebimentoRegistradoResposta>(await EstornarAsync(recebimento));

        Assert.NotNull(estornado.Recebimento.EstornadoEm);
        var depois = estornado.Pedido;
        Assert.Equal(("aguardando_sinal", (DateOnly?)null, 0m, 80m), (depois.Situacao, depois.EntregaPrevista, depois.Recebido, depois.APagar));
        Assert.All(depois.Cobrancas, c => Assert.Null(c.Vencimento));
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Historicos.CountAsync(h => h.PedidoId == pedido && h.De == StatusPedido.SinalPago)));
    }

    // RN71: a nova entrega aceita fica.
    [Fact]
    public async Task estorno_mantem_nova_entrega_aceita()
    {
        var pedido = await AceitoAsync();
        var combinada = new DateOnly(2027, 3, 15);
        var solicitacao = await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido}/solicitacoes",
            new SolicitacaoEntrada("Adiar", await VersaoAsync(pedido))), HttpStatusCode.Created);
        solicitacao = await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{solicitacao.Id}/resposta",
            new RespostaEntrada("aceitar", null, null, combinada, solicitacao.VersaoPedido)));
        await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/solicitacoes/{solicitacao.Id}/confirmacao",
            new ConfirmacaoEntrada(true, solicitacao.VersaoPedido)));
        var recebimento = await ReceberDeAsync(await CobrancaAsync(pedido), Entrada());

        var depois = (await LerAsync<RecebimentoRegistradoResposta>(await EstornarAsync(recebimento))).Pedido;

        Assert.Equal(("aguardando_sinal", (DateOnly?)combinada), (depois.Situacao, depois.EntregaPrevista));
        Assert.Equal(combinada, depois.Cobrancas.Single(c => c.Tipo == "saldo").Vencimento);
    }

    // RN71: a data remarcada pelo papeleiro não é uma nova entrega aceita; cai junto com o sinal.
    [Fact]
    public async Task estorno_descarta_entrega_remarcada()
    {
        var (pedido, recebimento) = await SinalPagoAsync();
        var remarcada = await _papeleiro.PatchAsJsonAsync($"{Rota}/{pedido}/entrega-prevista",
            new EntregaPrevistaEntrada(new DateOnly(2030, 1, 10), await VersaoAsync(pedido)));
        Assert.Equal(HttpStatusCode.OK, remarcada.StatusCode);

        var depois = (await LerAsync<RecebimentoRegistradoResposta>(await EstornarAsync(recebimento))).Pedido;

        Assert.Equal(("aguardando_sinal", (DateOnly?)null), (depois.Situacao, depois.EntregaPrevista));
        Assert.All(depois.Cobrancas, c => Assert.Null(c.Vencimento));
    }

    // CA107, RN71
    [Fact]
    public async Task estorno_em_producao_nao_muda()
    {
        var (pedido, recebimento) = await SinalPagoAsync();
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE pedido SET status = 'em_producao' WHERE id = {pedido}"));

        var depois = (await LerAsync<RecebimentoRegistradoResposta>(await EstornarAsync(recebimento))).Pedido;

        Assert.Equal(("em_producao", (DateOnly?)Vinte.AddDays(Prazo), 0m), (depois.Situacao, depois.EntregaPrevista, depois.Recebido));
    }

    // CA107
    [Fact]
    public async Task estorno_sem_motivo_422()
    {
        var (_, recebimento) = await SinalPagoAsync();

        Assert.Equal(["motivo"], await CamposAsync(await EstornarAsync(recebimento, "  ")));
        Assert.Equal(HttpStatusCode.NotFound, (await EstornarAsync(Guid.NewGuid())).StatusCode);
    }

    // As rotas são só da equipe: o próprio dono recebe 403, por isso não há caso de 404 para outro dono.
    [Fact]
    public async Task cliente_nao_estorna_nem_devolve_403()
    {
        var (pedido, recebimento) = await SinalPagoAsync();
        var ana = Pessoa("ana@exemplo.com");
        // É a dona de verdade: lê as cobranças do pedido.
        await LerAsync<CobrancasDoPedidoResposta>(await ana.GetAsync($"{Rota}/{pedido}/cobrancas"));

        Assert.Equal(HttpStatusCode.Forbidden,
            (await ana.PostAsJsonAsync($"/api/v1/recebimentos/{recebimento}/estorno", new EstornoEntrada("x"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DevolverAsync(pedido, Devolucao(10m, "excedente"), quem: ana)).StatusCode);
        Assert.Equal(0, await DevolucoesAsync());
        Assert.Null(await _api.NoBancoAsync(b => b.Recebimentos.Select(r => r.EstornadoEm).SingleAsync()));
    }

    // CA107
    [Fact]
    public async Task estorno_repetido()
    {
        var (pedido, recebimento) = await SinalPagoAsync();
        var primeiro = await LerAsync<RecebimentoRegistradoResposta>(await EstornarAsync(recebimento));
        _relogio.Fixo = Dia20.AddHours(1);
        var versao = await VersaoAsync(pedido);

        var segundo = await LerAsync<RecebimentoRegistradoResposta>(await EstornarAsync(recebimento, "Outro motivo"));

        var semMotivo = await LerAsync<RecebimentoRegistradoResposta>(await EstornarAsync(recebimento, " "));

        Assert.Equal(primeiro.Recebimento, segundo.Recebimento);
        Assert.Equal(primeiro.Recebimento, semMotivo.Recebimento);
        Assert.Equal(versao, await VersaoAsync(pedido));
        Assert.Equal("Lançado errado", await _api.NoBancoAsync(b => b.Recebimentos.Select(r => r.MotivoEstorno).SingleAsync()));
    }

    [Fact]
    public async Task estorno_de_dinheiro_devolvido_409()
    {
        var (pedido, recebimento) = await SinalPagoAsync();
        await CancelarAsync(pedido);
        await DevolvidoAsync(pedido, Devolucao(10m));

        Assert.Equal(HttpStatusCode.Conflict, (await EstornarAsync(recebimento)).StatusCode);
    }

    // CA41
    [Fact]
    public async Task devolucao_sinal_inteiro()
    {
        var (pedido, _) = await SinalPagoAsync();
        Assert.Null((await CobrancasAsync(pedido)).DevolucaoSugerida);
        await CancelarAsync(pedido);
        Assert.Equal(40m, (await CobrancasAsync(pedido)).DevolucaoSugerida);
        // CA148: o dono não vê a sugestão.
        Assert.Null((await LerAsync<CobrancasDoPedidoResposta>(await Pessoa("ana@exemplo.com").GetAsync($"{Rota}/{pedido}/cobrancas"))).DevolucaoSugerida);

        var depois = await DevolvidoAsync(pedido, Devolucao(40m));

        Assert.Equal((0m, 0m, (decimal?)0m), (depois.Recebido, depois.APagar, depois.DevolucaoSugerida));
        Assert.Single(depois.Devolucoes);
    }

    // CA42
    [Fact]
    public async Task devolucao_com_custo_retido()
    {
        var (pedido, _) = await SinalPagoAsync();
        await CancelarAsync(pedido);

        Assert.Equal(["custoRetido"], await CamposAsync(await DevolverAsync(pedido, Devolucao(30m, "desistencia_depois_compra", 15m))));
        var depois = await DevolvidoAsync(pedido, Devolucao(25m, "desistencia_depois_compra", 15m));

        Assert.Equal((15m, (decimal?)0m), (depois.Recebido, depois.DevolucaoSugerida));
    }

    // CA42
    [Fact]
    public async Task custo_em_outra_causa_422()
    {
        var (pedido, _) = await SinalPagoAsync();
        Assert.Equal(["causa"], await CamposAsync(await DevolverAsync(pedido, Devolucao(10m))));
        await CancelarAsync(pedido);

        Assert.Equal(["custoRetido"], await CamposAsync(await DevolverAsync(pedido, Devolucao(10m, custo: 5m))));
        Assert.Equal(0, await DevolucoesAsync());
    }

    // CA42
    [Fact]
    public async Task valor_acima_do_liquido_422()
    {
        var (pedido, _) = await SinalPagoAsync();
        await CancelarAsync(pedido);

        Assert.Equal(["valor"], await CamposAsync(await DevolverAsync(pedido, Devolucao(40.01m))));
        Assert.Equal(0, await DevolucoesAsync());
    }

    // CA43, RN44
    [Fact]
    public async Task excedente_so_por_devolucao()
    {
        var pedido = await AceitoAsync();
        await RecebidoAsync(await CobrancaAsync(pedido), Entrada(90m, confirmar: true));

        Assert.Equal(10m, (await CobrancasAsync(pedido)).Excedente);
        Assert.Equal(["valor"], await CamposAsync(await DevolverAsync(pedido, Devolucao(10.01m, "excedente"))));
        var depois = await DevolvidoAsync(pedido, Devolucao(10m, "excedente"));

        Assert.Equal((80m, 0m, 0m, "sinal_pago"), (depois.Recebido, depois.APagar, depois.Excedente, depois.Situacao));
        Assert.Equal(["valor"], await CamposAsync(await DevolverAsync(pedido, Devolucao(0.01m, "excedente"))));
    }

    // CA43
    [Fact]
    public async Task devolucao_sem_motivo_422()
    {
        var (pedido, _) = await SinalPagoAsync();

        Assert.Equal(["motivo"], await CamposAsync(await DevolverAsync(pedido, Devolucao(10m, "excedente", motivo: " "))));
        Assert.Equal(HttpStatusCode.NotFound, (await DevolverAsync(Guid.NewGuid(), Devolucao(10m))).StatusCode);
    }

    // CA43, RN72
    [Fact]
    public async Task devolucao_idempotente()
    {
        var (pedido, _) = await SinalPagoAsync();
        await CancelarAsync(pedido);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => DevolverAsync(pedido, Devolucao(40m), "mesma")));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        Assert.Equal(1, await DevolucoesAsync());
        var outros = new[]
        {
            Devolucao(39m), Devolucao(40m, motivo: "Outro"), Devolucao(40m, "excedente"),
            Devolucao(40m) with { DevolvidoEm = Vinte.AddDays(-1) },
        };
        foreach (var outro in outros)
            Assert.Equal(HttpStatusCode.Conflict, (await DevolverAsync(pedido, outro, "mesma")).StatusCode);
        var (outroPedido, _) = await SinalPagoAsync();
        await CancelarAsync(outroPedido);
        Assert.Equal(HttpStatusCode.Conflict, (await DevolverAsync(outroPedido, Devolucao(40m), "mesma")).StatusCode);
        Assert.Equal(1, await DevolucoesAsync());
    }

    // Auditoria: uma linha por estorno e por devolução; a repetição não grava outra.
    [Fact]
    public async Task estorno_e_devolucao_auditados_uma_vez()
    {
        var (pedido, recebimento) = await SinalPagoAsync();
        await LerAsync<RecebimentoRegistradoResposta>(await EstornarAsync(recebimento));
        await LerAsync<RecebimentoRegistradoResposta>(await EstornarAsync(recebimento));
        await ReceberDeAsync(await CobrancaAsync(pedido), Entrada());
        await CancelarAsync(pedido);
        for (var i = 0; i < 2; i++)
            await LerAsync<DevolucaoRegistradaResposta>(await DevolverAsync(pedido, Devolucao(40m), "uma"), HttpStatusCode.Created);

        var devolucao = await _api.NoBancoAsync(b => b.Devolucoes.Select(d => d.Id).SingleAsync());
        var usuario = await _api.NoBancoAsync(b => b.Usuarios.Where(u => u.Email == "beto@exemplo.com").Select(u => (Guid?)u.Id).SingleAsync());
        var linhas = await _api.NoBancoAsync(b => b.Auditorias
            .Where(a => a.RegistroId == devolucao || (a.RegistroId == recebimento && a.Acao == AcaoAuditoria.Alterou))
            .Select(a => new { a.Tabela, a.RegistroId, a.Acao, a.UsuarioId }).ToListAsync());

        Assert.Equal(2, linhas.Count);
        Assert.Contains(new { Tabela = "recebimento", RegistroId = recebimento, Acao = AcaoAuditoria.Alterou, UsuarioId = usuario }, linhas);
        Assert.Contains(new { Tabela = "devolucao", RegistroId = devolucao, Acao = AcaoAuditoria.Criou, UsuarioId = usuario }, linhas);
    }

    // Risco §9: a trava do pedido não deixa devolver o mesmo dinheiro duas vezes.
    [Fact]
    public async Task devolucoes_simultaneas_nao_passam_do_liquido()
    {
        var (pedido, _) = await SinalPagoAsync();
        await CancelarAsync(pedido);

        var respostas = await Task.WhenAll(DevolverAsync(pedido, Devolucao(30m), "a"), DevolverAsync(pedido, Devolucao(30m), "b"));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(["valor"], await CamposAsync(respostas.Single(r => r.StatusCode != HttpStatusCode.Created)));
        Assert.Equal(1, await DevolucoesAsync());
    }

    [Fact]
    public async Task estornos_simultaneos_um_grava()
    {
        var (pedido, recebimento) = await SinalPagoAsync();

        var respostas = await Task.WhenAll(EstornarAsync(recebimento, "um"), EstornarAsync(recebimento, "dois"));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        var lidas = await Task.WhenAll(respostas.Select(r => LerAsync<RecebimentoRegistradoResposta>(r)));
        Assert.Equal(lidas[0].Recebimento, lidas[1].Recebimento);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Auditorias.CountAsync(a => a.RegistroId == recebimento && a.Acao == AcaoAuditoria.Alterou)));
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Historicos.CountAsync(h => h.PedidoId == pedido && h.De == StatusPedido.SinalPago)));
    }

    // CA108
    [Fact]
    public async Task alteracao_aumenta_apos_quitado()
    {
        var (pedido, _) = await SinalPagoAsync();
        await RecebidoAsync(await CobrancaAsync(pedido, "saldo"), Entrada());

        await MudarTotalAsync(pedido, 100m);

        var depois = await CobrancasAsync(pedido);
        Assert.Equal((100m, 80m, 20m, 0m), (depois.Total, depois.Recebido, depois.APagar, depois.Excedente));
        // O que falta da cobrança do saldo entra sem confirmação.
        var quitado = await RecebidoAsync(await CobrancaAsync(pedido, "saldo"), Entrada(20m));
        Assert.Equal((0m, 0m), (quitado.APagar, quitado.Excedente));
    }

    // CA108
    [Fact]
    public async Task alteracao_reduz_gera_excedente()
    {
        var (pedido, _) = await SinalPagoAsync();
        await RecebidoAsync(await CobrancaAsync(pedido, "saldo"), Entrada());

        // O total igual ao sinal cancela a cobrança do saldo: o que foi recebido nela continua contando.
        await MudarTotalAsync(pedido, 40m);

        var depois = await CobrancasAsync(pedido);
        Assert.Equal((40m, 80m, 0m, 40m), (depois.Total, depois.Recebido, depois.APagar, depois.Excedente));
        Assert.True(depois.Cobrancas.Single(c => c.Tipo == "saldo").Cancelada);

        // Subindo de novo, a cobrança nova só pede o que falta ao pedido.
        await MudarTotalAsync(pedido, 90m);
        var novo = await CobrancasAsync(pedido);
        Assert.Equal((10m, 0m), (novo.APagar, novo.Excedente));
        var saldo = novo.Cobrancas.Single(c => c.Tipo == "saldo" && !c.Cancelada).Id;
        Assert.Equal(0m, (await RecebidoAsync(saldo, Entrada(10m))).APagar);
    }

    // CA108, CA96
    [Fact]
    public async Task cancelado_mantem_recebimentos()
    {
        var (pedido, _) = await SinalPagoAsync();
        await RecebidoAsync(await CobrancaAsync(pedido, "saldo"), Entrada());

        await CancelarAsync(pedido);

        var depois = await CobrancasAsync(pedido);
        Assert.All(depois.Cobrancas, c => Assert.True(c.Cancelada));
        Assert.Equal((80m, 0m, (decimal?)80m), (depois.Recebido, depois.APagar, depois.DevolucaoSugerida));
    }
}
