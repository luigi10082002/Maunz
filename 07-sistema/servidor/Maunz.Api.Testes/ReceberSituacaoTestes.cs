using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>Produção, pronto e entrega (S5 P4): CA09, CA34, CA35 e CA83. Reaproveita o cenário do recebimento.</summary>
public sealed partial class ReceberRecebimentoTestes
{
    private async Task<HttpResponseMessage> SituacaoAsync(Guid pedido, string situacao, int? versao = null, HttpClient? quem = null) =>
        await (quem ?? _papeleiro).PostAsJsonAsync($"{Rota}/{pedido}/situacao", new SituacaoEntrada(situacao, versao ?? await VersaoAsync(pedido)));

    private async Task<PedidoResposta> MudadoAsync(Guid pedido, string situacao) => await LerAsync<PedidoResposta>(await SituacaoAsync(pedido, situacao));

    /// <summary>Pedido de R$ 80,00 pronto, só com o sinal pago.</summary>
    private async Task<Guid> ProntoAsync()
    {
        var (pedido, _) = await SinalPagoAsync();
        await MudadoAsync(pedido, "em_producao");
        await MudadoAsync(pedido, "pronto");
        return pedido;
    }

    private async Task PagarSaldoAsync(Guid pedido) => await ReceberDeAsync(await CobrancaAsync(pedido, "saldo"), Entrada());

    private async Task<string> RecusaAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(["situacao"], await CamposAsync(resposta));
        using var doc = System.Text.Json.JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").GetProperty("situacao")[0].GetString()!;
    }

    private Task<int> HistoricosAsync(Guid pedido) => _api.NoBancoAsync(b => b.Historicos.CountAsync(h => h.PedidoId == pedido));

    private async Task<string> SituacaoAtualAsync(Guid pedido) =>
        (await _papeleiro.GetFromJsonAsync<PedidoResposta>($"{Rota}/{pedido}"))!.Situacao;

    // CA09, CA34
    [Fact]
    public async Task producao_sem_sinal_422()
    {
        var pedido = await AceitoAsync();

        var recusa = await RecusaAsync(await SituacaoAsync(pedido, "em_producao"));

        Assert.Contains("faltam R$ 40,00", recusa);
        Assert.Equal("aguardando_sinal", await SituacaoAtualAsync(pedido));
    }

    [Fact]
    public async Task producao_sinal_parcial_422()
    {
        var pedido = await AceitoAsync();
        await ReceberDeAsync(await CobrancaAsync(pedido), Entrada(15m, confirmar: true));

        Assert.Contains("faltam R$ 25,00", await RecusaAsync(await SituacaoAsync(pedido, "em_producao")));
    }

    [Fact]
    public async Task producao_com_sinal_200()
    {
        var (pedido, _) = await SinalPagoAsync();
        async Task<List<Guid?>> MudancasAuditadas() => [.. (await _api.NoBancoAsync(b => b.Auditorias
                .Where(a => a.Tabela == "pedido" && a.RegistroId == pedido).OrderBy(a => a.CriadoEm).ThenBy(a => a.Id)
                .Select(a => new { a.Alteracoes, a.UsuarioId }).ToListAsync()))
            .Where(a => a.Alteracoes?.Contains("status") == true).Select(a => a.UsuarioId)];
        var antes = (await MudancasAuditadas()).Count;

        Assert.Equal("em_producao", (await MudadoAsync(pedido, "em_producao")).Situacao);
        Assert.Equal("pronto", (await MudadoAsync(pedido, "pronto")).Situacao);

        var avisos = await AvisosAsync(pedido);
        Assert.DoesNotContain("pedido_em_producao", avisos); // cliente sem conta
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Historicos.CountAsync(h => h.PedidoId == pedido && h.Para == StatusPedido.EmProducao && h.UsuarioId != null)));
        // Uma linha de auditoria por mudança, com o usuário.
        var depois = await MudancasAuditadas();
        Assert.Equal(antes + 2, depois.Count);
        Assert.All(depois.Skip(antes), u => Assert.NotNull(u));
    }

    [Fact]
    public async Task producao_com_solicitacao_aberta_422()
    {
        var (pedido, _) = await SinalPagoAsync();
        await LerAsync<SolicitacaoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{pedido}/solicitacoes",
            new SolicitacaoEntrada("Mudar", await VersaoAsync(pedido))), HttpStatusCode.Created);

        Assert.Contains("solicitação aberta", await RecusaAsync(await SituacaoAsync(pedido, "em_producao")));
        Assert.Equal("sinal_pago", await SituacaoAtualAsync(pedido));
    }

    // CA35, RN41
    [Fact]
    public async Task entrega_com_saldo_422_mostra_falta()
    {
        var pedido = await ProntoAsync();

        Assert.Contains("faltam R$ 40,00", await RecusaAsync(await SituacaoAsync(pedido, "entregue")));
        Assert.Equal("pronto", await SituacaoAtualAsync(pedido));
    }

    [Fact]
    public async Task entrega_paga_grava_entregue_em()
    {
        var pedido = await ProntoAsync();
        await PagarSaldoAsync(pedido);
        _relogio.Fixo = Dia20.AddDays(5);

        Assert.Equal("entregue", (await MudadoAsync(pedido, "entregue")).Situacao);

        Assert.Equal(Dia20.AddDays(5), await _api.NoBancoAsync(async b => (await b.Pedidos.SingleAsync(p => p.Id == pedido)).EntregueEm));
    }

    // CA83
    // CA150: estorno em produção não impede "pronto", mas a entrega exige o pagamento todo.
    [Fact]
    public async Task estorno_em_producao_libera_pronto_e_recusa_entrega()
    {
        var (pedido, recebimento) = await SinalPagoAsync();
        await MudadoAsync(pedido, "em_producao");
        Assert.Equal(HttpStatusCode.OK, (await EstornarAsync(recebimento)).StatusCode);

        Assert.Equal("pronto", (await MudadoAsync(pedido, "pronto")).Situacao);
        Assert.Contains("faltam R$ 80,00", await RecusaAsync(await SituacaoAsync(pedido, "entregue")));
        Assert.Equal("pronto", await SituacaoAtualAsync(pedido));
    }

    [Fact]
    public async Task salto_de_situacao_422()
    {
        var (pedido, _) = await SinalPagoAsync();
        var antes = await HistoricosAsync(pedido);

        await RecusaAsync(await SituacaoAsync(pedido, "pronto"));
        await RecusaAsync(await SituacaoAsync(pedido, "entregue"));
        await RecusaAsync(await SituacaoAsync(pedido, "cancelado"));
        await RecusaAsync(await SituacaoAsync(pedido, "sinal_pago"));

        Assert.Equal(("sinal_pago", antes), (await SituacaoAtualAsync(pedido), await HistoricosAsync(pedido)));
    }

    [Fact]
    public async Task versao_antiga_409()
    {
        var (pedido, _) = await SinalPagoAsync();

        var resposta = await SituacaoAsync(pedido, "em_producao", await VersaoAsync(pedido) - 1);

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Equal("sinal_pago", await SituacaoAtualAsync(pedido));
    }

    [Fact]
    public async Task repetir_situacao_nao_duplica_historico()
    {
        var (pedido, _) = await SinalPagoAsync();
        var versao = await VersaoAsync(pedido);
        var primeira = await LerAsync<PedidoResposta>(await SituacaoAsync(pedido, "em_producao", versao));
        var antes = await HistoricosAsync(pedido);

        var repetida = await LerAsync<PedidoResposta>(await SituacaoAsync(pedido, "em_producao", versao));

        Assert.Equal((primeira.Versao, antes), (repetida.Versao, await HistoricosAsync(pedido)));
    }

    [Fact]
    public async Task situacao_so_pelo_papeleiro()
    {
        var (pedido, _) = await SinalPagoAsync();
        var financeiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Fin", "fin@exemplo.com", "financeiro"));
        var versao = await VersaoAsync(pedido);

        Assert.Equal(HttpStatusCode.Forbidden, (await SituacaoAsync(pedido, "em_producao", versao, financeiro)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await SituacaoAsync(pedido, "em_producao", versao, Pessoa("ana@exemplo.com"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SituacaoAsync(Guid.NewGuid(), "em_producao", versao)).StatusCode);
    }

    [Fact]
    public async Task cliente_com_conta_recebe_os_avisos()
    {
        var conta = await _api.NoBancoAsync(async b =>
        {
            var usuario = new Usuario(Guid.NewGuid(), "Ana", "ana@exemplo.com", Dia20);
            b.Add(usuario);
            await b.SaveChangesAsync();
            await b.Database.ExecuteSqlAsync($"UPDATE cliente SET usuario_id = {usuario.Id} WHERE id = {_cliente}");
            return usuario.Id;
        });
        var pedido = await AceitoAsync(percentual: 0m, termos: false);
        await MudadoAsync(pedido, "em_producao");
        await MudadoAsync(pedido, "pronto");
        await ReceberDeAsync(await CobrancaAsync(pedido, "saldo"), Entrada(80m));
        await MudadoAsync(pedido, "entregue");

        var avisos = await _api.NoBancoAsync(b => b.Notificacoes.Where(n => n.PedidoId == pedido && n.UsuarioId == conta).Select(n => n.Tipo).ToListAsync());

        Assert.Superset(new HashSet<string> { "pedido_em_producao", "pedido_pronto", "pedido_entregue" }, avisos.ToHashSet());
    }
}
