using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Maunz.Api.Testes.Apoio;
using Maunz.Api.Modulos.Receber.Dominio;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Configurações, resumo, envio, devolução e aceite (S4 P4): CA10, CA33, CA39, CA40 e CA90 a CA93.</summary>
[Collection(BancoColecao.Nome)]
public sealed class PedidosFluxoTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/pedidos";
    private const string Papelaria = "/api/v1/papelaria";
    private static readonly DateTimeOffset Agora = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    private const int Prazo = 15;
    private readonly Relogio _relogio = new();
    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!;
    private Guid _cliente, _conta, _modelo, _preto, _azul, _espiral, _elastico, _tinta, _ficha;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync(), _relogio);
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        await _api.NoBancoAsync(async b =>
        {
            var conta = new Usuario(Guid.NewGuid(), "Ana", "ana@exemplo.com", Agora);
            b.Add(conta);
            var cliente = new Cliente("Ana Souza", "ana@exemplo.com", null, null, null, null, Agora);
            b.Entry(cliente).Property(c => c.UsuarioId).CurrentValue = conta.Id;
            var papel = new Papel(Guid.NewGuid(), "Sulfite 90 g", 90, 0.11m);
            var medidas = new MedidasModelo(145m, 215m, 140m, 210m, 96, 1.9m, 16, 8m, 2.5m, 20m, 3m, 190m, 10m);
            var modelo = new Modelo(papel.Id, "A5", null, "caderno", "wire-o", medidas, 74m, 7, null, Agora);
            modelo.Atualizar(papel.Id, "A5", null, "caderno", "wire-o", medidas, 74m, 7, true, Agora);
            var parte = new Parte(Guid.NewGuid(), modelo.Id, "elastico", "Elástico", PermissaoParte.Lista, true, 1);
            var preto = new Opcao(Guid.NewGuid(), parte.Id, "Preto", "{}", 0m, true, true, 1);
            var azul = new Opcao(Guid.NewGuid(), parte.Id, "Azul", "{}", 6m, false, true, 2);
            var espiral = new Insumo("Wire-o", UnidadeMedida.Un, 1.5m, 0m, null, Agora);
            var elastico = new Insumo("Elástico", UnidadeMedida.M, 0.8m, 0m, null, Agora);
            var tinta = new Insumo("Ilhós azul", UnidadeMedida.Un, 0.25m, 0m, null, Agora);
            var ficha = new FichaTecnica(modelo.Id, 1, true, null, null, Agora);
            b.AddRange(cliente, papel, modelo, parte, preto, azul, espiral, elastico, tinta, ficha,
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, espiral.Id, OrigemConsumo.Base, null, TipoConsumo.Fixo, 1m, null),
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, elastico.Id, OrigemConsumo.Base, null, TipoConsumo.Formula, null, CorteElastico.Nome),
                new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, tinta.Id, OrigemConsumo.Opcao, azul.Id, TipoConsumo.Fixo, 2m, null));
            await b.SaveChangesAsync();
            (_cliente, _conta, _modelo, _preto, _azul) = (cliente.Id, conta.Id, modelo.Id, preto.Id, azul.Id);
            (_espiral, _elastico, _tinta, _ficha) = (espiral.Id, elastico.Id, tinta.Id, ficha.Id);
            return true;
        });
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    /// <summary>Hora de verdade, até o teste fixar uma.</summary>
    private sealed class Relogio : TimeProvider
    {
        public DateTimeOffset? Fixo { get; set; }
        public override DateTimeOffset GetUtcNow() => Fixo ?? base.GetUtcNow();
    }

    /// <summary>Rascunho com um item azul (R$ 80,00 cada).</summary>
    private async Task<PedidoResposta> RascunhoAsync(int quantidade = 1, Guid? opcao = null)
    {
        var pedido = (await (await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(_cliente))).Content.ReadFromJsonAsync<PedidoResposta>())!;
        var resposta = await _papeleiro.PutAsJsonAsync($"{Rota}/{pedido.Id}/itens",
            new ItensEntrada([new ItemEntrada(_modelo, quantidade, [opcao ?? _azul])], pedido.Versao));
        return await LerAsync(resposta);
    }

    private static async Task<PedidoResposta> LerAsync(HttpResponseMessage resposta)
    {
        Assert.True(resposta.StatusCode == HttpStatusCode.OK, await resposta.Content.ReadAsStringAsync());
        return (await resposta.Content.ReadFromJsonAsync<PedidoResposta>())!;
    }

    private Task<HttpResponseMessage> EnviarAsync(PedidoResposta p, bool? conferencia = true, decimal? total = null) =>
        _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/envio", new EnvioEntrada(conferencia, total ?? p.Total, p.Versao));

    private Task<HttpResponseMessage> DevolverAsync(PedidoResposta p, string? comentario, decimal? ajuste = null) =>
        _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/devolucao", new DevolucaoEntrada(comentario, p.Versao, ajuste));

    private Task<HttpResponseMessage> AceitarAsync(PedidoResposta p, int? prazo = Prazo) =>
        _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/aceite", new AceiteEntrada(prazo, p.Versao));

    private async Task<PedidoResposta> EnviadoAsync(int quantidade = 1) => await LerAsync(await EnviarAsync(await RascunhoAsync(quantidade)));

    private async Task<ResumoResposta> ResumoAsync(Guid id) => (await _papeleiro.GetFromJsonAsync<ResumoResposta>($"{Rota}/{id}/resumo"))!;

    private Task<bool> MudarOpcaoAsync(decimal acrescimo, bool ativo = true) => _api.NoBancoAsync(async b =>
        await b.Opcoes.Where(o => o.Id == _azul).ExecuteUpdateAsync(s => s.SetProperty(o => o.Acrescimo, acrescimo).SetProperty(o => o.Ativo, ativo)) == 1);

    private static async Task<string[]> CamposAsync(HttpResponseMessage resposta)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return [.. doc.RootElement.GetProperty("errors").EnumerateObject().Select(e => e.Name)];
    }

    private async Task<PapelariaResposta> ConfigurarSinalAsync(decimal percentual, string? fuso = null)
    {
        var p = (await _papeleiro.GetFromJsonAsync<PapelariaResposta>(Papelaria))!;
        var resposta = await _papeleiro.PatchAsJsonAsync(Papelaria,
            new PapelariaEntrada(p.Nome, null, percentual, null, 5, 3, p.TextoConfirmacao, p.Versao, fuso));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<PapelariaResposta>())!;
    }

    [Fact]
    public async Task Papelaria_nasce_neutra_e_a_edicao_exige_dados_validos_e_a_versao()
    {
        var inicial = (await _papeleiro.GetFromJsonAsync<PapelariaResposta>(Papelaria))!;
        Assert.Equal(("Minha papelaria", 50m), (inicial.Nome, inicial.PercentualSinal));
        Assert.NotEmpty(inicial.TextoConfirmacao);

        var invalida = await _papeleiro.PatchAsJsonAsync(Papelaria, new PapelariaEntrada(" ", null, 101m, 0, null, 0, "", inicial.Versao));
        Assert.Equal(["anosRetencaoFinanceiro", "diasLembreteSinal", "diasRetencaoFoto", "nome", "percentualSinal", "textoConfirmacao"], (await CamposAsync(invalida)).Order());

        var nova = await ConfigurarSinalAsync(40m);
        Assert.Equal(40m, nova.PercentualSinal);
        var antiga = await _papeleiro.PatchAsJsonAsync(Papelaria, new PapelariaEntrada("X", null, 30m, null, 5, 3, "ok", inicial.Versao));
        Assert.Equal(HttpStatusCode.Conflict, antiga.StatusCode);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Auditorias.CountAsync(a => a.Tabela == "papelaria")));
    }

    [Theory]
    [InlineData(40, 80.00, 32.00, 48.00)]
    [InlineData(33.33, 80.00, 26.66, 53.34)]
    public async Task Resumo_mostra_o_sinal_pelo_percentual_configurado_em_centavos(decimal percentual, decimal total, decimal sinal, decimal saldo)
    {
        await ConfigurarSinalAsync(percentual);
        var rascunho = await RascunhoAsync();

        var resumo = await ResumoAsync(rascunho.Id);

        Assert.Equal((total, percentual, sinal, saldo), (resumo.Total, resumo.PercentualSinal, resumo.Sinal, resumo.Saldo));
        Assert.Equal(rascunho.Versao, resumo.Versao);
        Assert.Single(resumo.Itens);
        Assert.NotEmpty(resumo.TextoConfirmacao);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public async Task Envio_sem_conferencia_e_recusado(bool? conferencia)
    {
        var rascunho = await RascunhoAsync();

        Assert.Equal(["conferencia"], await CamposAsync(await EnviarAsync(rascunho, conferencia)));

        Assert.Equal("rascunho", (await ResumoAsync(rascunho.Id)).Situacao);
    }

    [Fact]
    public async Task Envio_recusa_rascunho_vazio_item_invalido_e_versao_antiga()
    {
        var vazio = (await (await _papeleiro.PostAsJsonAsync(Rota, new PedidoEntrada(_cliente))).Content.ReadFromJsonAsync<PedidoResposta>())!;
        Assert.Equal(["itens"], await CamposAsync(await EnviarAsync(vazio)));

        var rascunho = await RascunhoAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAsync(rascunho with { Versao = rascunho.Versao - 1 })).StatusCode);

        await MudarOpcaoAsync(6m, ativo: false);
        Assert.Equal(["itens[0]"], await CamposAsync(await EnviarAsync(rascunho)));

        await MudarOpcaoAsync(6m);
        await _api.NoBancoAsync(b => b.Modelos.Where(m => m.Id == _modelo).ExecuteUpdateAsync(s => s.SetProperty(m => m.Publicado, false)));
        Assert.Equal(["itens[0]"], await CamposAsync(await EnviarAsync(rascunho)));
    }

    [Fact]
    public async Task Preco_mudado_pede_nova_conferencia_e_depois_do_envio_fica_congelado()
    {
        var rascunho = await RascunhoAsync();
        await MudarOpcaoAsync(10m);
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAsync(rascunho)).StatusCode); // viu 80, agora é 84

        var enviado = await LerAsync(await EnviarAsync(rascunho, total: 84m));
        await MudarOpcaoAsync(50m, ativo: false);

        var depois = await ResumoAsync(enviado.Id);
        Assert.Equal(("enviado", 84m), (depois.Situacao, depois.Total));
        Assert.Null(Assert.Single(depois.Itens).Motivo);
        await _api.NoBancoAsync(async b =>
        {
            var versao = await b.PedidoVersoes.Include(v => v.Itens).SingleAsync(v => v.PedidoId == enviado.Id);
            Assert.Equal((84m, 84m), (versao.Total, versao.Itens[0].PrecoUnitario));
            Assert.NotNull(versao.AceitoClienteEm);
            Assert.True(await b.Historicos.AnyAsync(h => h.PedidoId == enviado.Id && h.De == StatusPedido.Rascunho && h.Para == StatusPedido.Enviado));
            var aviso = await b.Notificacoes.SingleAsync(n => n.PedidoId == enviado.Id);
            Assert.Equal("pedido_enviado", aviso.Tipo);
            Assert.NotEqual(_conta, aviso.UsuarioId); // vai para o papeleiro
            return true;
        });
    }

    [Fact]
    public async Task Devolucao_exige_comentario_volta_a_rascunho_e_guarda_a_versao_enviada()
    {
        var enviado = await EnviadoAsync();
        Assert.Equal(["comentario"], await CamposAsync(await DevolverAsync(enviado, "   ")));
        Assert.Equal(HttpStatusCode.Conflict, (await DevolverAsync(enviado with { Versao = enviado.Versao - 1 }, "x")).StatusCode);

        var devolvido = await LerAsync(await DevolverAsync(enviado, " Troque a cor. "));

        Assert.Equal(("rascunho", 80m), (devolvido.Situacao, devolvido.Total));
        await _api.NoBancoAsync(async b =>
        {
            Assert.Equal("Troque a cor.", (await b.Comentarios.SingleAsync(c => c.PedidoId == enviado.Id)).Texto);
            Assert.Equal("Troque a cor.", (await b.Historicos.SingleAsync(h => h.PedidoId == enviado.Id && h.Para == StatusPedido.Rascunho && h.De != null)).Observacao);
            var versoes = await b.PedidoVersoes.Include(v => v.Itens).Where(v => v.PedidoId == enviado.Id).OrderBy(v => v.Numero).ToListAsync();
            Assert.Equal([(short)1, (short)2], versoes.Select(v => v.Numero));
            Assert.All(versoes, v => Assert.Single(v.Itens));
            Assert.Equal(versoes[1].Id, (await b.Pedidos.SingleAsync(p => p.Id == enviado.Id)).VersaoVigenteId);
            Assert.Equal(_conta, (await b.Notificacoes.SingleAsync(n => n.Tipo == "pedido_devolvido")).UsuarioId);
            return true;
        });
        // Pode ajustar e enviar de novo; e continua sem poder apagar.
        Assert.Equal(HttpStatusCode.Conflict, (await _papeleiro.DeleteAsync($"{Rota}/{enviado.Id}")).StatusCode);
        Assert.Equal("enviado", (await LerAsync(await EnviarAsync(devolvido))).Situacao);
    }

    [Fact]
    public async Task Aceite_grava_o_consumo_e_as_cobrancas_e_repetir_nao_duplica()
    {
        var enviado = await EnviadoAsync(quantidade: 2);
        Assert.Equal(["prazoProducaoDias"], await CamposAsync(await AceitarAsync(enviado, null)));
        Assert.Equal(["prazoProducaoDias"], await CamposAsync(await AceitarAsync(enviado, 0)));
        Assert.Equal(HttpStatusCode.Conflict, (await AceitarAsync(enviado with { Versao = enviado.Versao - 1 })).StatusCode);

        var aceito = await LerAsync(await AceitarAsync(enviado));
        var repetido = await LerAsync(await AceitarAsync(enviado)); // mesma versão antiga, como num reenvio

        Assert.Equal(("aguardando_sinal", aceito.Versao), (aceito.Situacao, repetido.Versao));
        await ConfigurarSinalAsync(10m); // a cobrança gravada não muda
        var resumo = await ResumoAsync(enviado.Id);
        Assert.Equal((80m * 2, 80m, 80m), (resumo.Total, resumo.Sinal, resumo.Saldo));
        await ConfereAceiteAsync(enviado.Id);
    }

    /// <summary>Duas peças azuis: 2 wire-o, o corte do elástico em metros e 4 ilhós.</summary>
    private Task<bool> ConfereAceiteAsync(Guid id) => _api.NoBancoAsync(async b =>
    {
        var cobrancas = await b.ContasReceber.Where(c => c.PedidoId == id).OrderBy(c => c.Tipo).ToListAsync();
        Assert.Equal([(TipoCobranca.Sinal, 80m, (DateOnly?)null), (TipoCobranca.Saldo, 80m, (DateOnly?)null)], cobrancas.Select(c => (c.Tipo, c.Valor, c.Vencimento)));
        var item = await b.Itens.SingleAsync(i => b.PedidoVersoes.Any(v => v.Id == i.VersaoId && v.PedidoId == id));
        var consumo = await b.ItemConsumos.Where(c => c.ItemId == item.Id).ToDictionaryAsync(c => c.InsumoId, c => (c.Quantidade, c.CustoUnitario));
        Assert.Equal(3, consumo.Count);
        Assert.Equal((2m, 1.5m), consumo[_espiral]);
        Assert.Equal((Math.Round(item.CorteElasticoMm!.Value * 2 / 1000m, 3), 0.8m), consumo[_elastico]);
        Assert.Equal((4m, 0.25m), consumo[_tinta]);
        Assert.Single(await b.Historicos.Where(h => h.PedidoId == id && h.Para == StatusPedido.AguardandoSinal).ToListAsync());
        Assert.Equal(1, await b.Notificacoes.CountAsync(n => n.PedidoId == id && n.Tipo == "pedido_aceito" && n.UsuarioId == _conta));
        var pedido = await b.Pedidos.SingleAsync(p => p.Id == id);
        Assert.Null(pedido.EntregaPrevista); // só quando o sinal for pago
        Assert.Equal((short)Prazo, (await b.PedidoVersoes.SingleAsync(v => v.PedidoId == id)).PrazoProducaoDias);
        Assert.NotNull(pedido.FechadoEm);
        return true;
    });

    [Fact]
    public async Task Aceite_cobra_o_percentual_visto_no_envio()
    {
        await ConfigurarSinalAsync(40m);
        var enviado = await EnviadoAsync();
        await ConfigurarSinalAsync(90m);
        Assert.Equal((40m, 32m), ((await ResumoAsync(enviado.Id)).PercentualSinal, (await ResumoAsync(enviado.Id)).Sinal));

        await LerAsync(await AceitarAsync(enviado));

        var valores = await _api.NoBancoAsync(b => b.ContasReceber.OrderBy(c => c.Tipo).Select(c => c.Valor).ToListAsync());
        Assert.Equal([32m, 48m], valores);
    }

    [Theory]
    [InlineData("America/Sao_Paulo", "2027-01-09")] // 22h30 de Brasília ainda é dia 9, mesmo já sendo dia 10 em UTC
    [InlineData("Europe/Lisbon", "2027-01-10")]
    public async Task Sem_sinal_a_entrega_conta_do_dia_do_aceite_no_fuso_da_papelaria(string fuso, string dia)
    {
        await ConfigurarSinalAsync(0m, fuso);
        var enviado = await EnviadoAsync();
        _relogio.Fixo = new DateTimeOffset(2027, 1, 10, 1, 30, 0, TimeSpan.Zero);

        await LerAsync(await AceitarAsync(enviado));

        var entrega = DateOnly.Parse(dia).AddDays(Prazo);
        await _api.NoBancoAsync(async b =>
        {
            var cobranca = await b.ContasReceber.SingleAsync();
            Assert.Equal((TipoCobranca.Saldo, 80m, entrega), (cobranca.Tipo, cobranca.Valor, cobranca.Vencimento!.Value));
            Assert.Equal(entrega, (await b.Pedidos.SingleAsync(p => p.Id == enviado.Id)).EntregaPrevista);
            return true;
        });
    }

    [Theory]
    [InlineData(3650, HttpStatusCode.OK)]
    [InlineData(3651, HttpStatusCode.UnprocessableEntity)]
    public async Task Prazo_de_producao_vai_ate_3650_dias(int prazo, HttpStatusCode esperado)
    {
        var resposta = await AceitarAsync(await EnviadoAsync(), prazo);

        Assert.Equal(esperado, resposta.StatusCode);
    }

    [Fact]
    public async Task Fuso_desconhecido_e_recusado()
    {
        var p = (await _papeleiro.GetFromJsonAsync<PapelariaResposta>(Papelaria))!;
        Assert.Equal("America/Sao_Paulo", p.Fuso);

        foreach (var fuso in new[] { "Marte/Olimpo", "E. South America Standard Time" })
            Assert.Equal(["fuso"], await CamposAsync(await _papeleiro.PatchAsJsonAsync(Papelaria,
                new PapelariaEntrada(p.Nome, null, 50m, null, 5, 3, p.TextoConfirmacao, p.Versao, fuso))));
    }

    [Fact]
    public async Task Ajuste_na_devolucao_entra_na_versao_nova_e_o_total_nao_fica_negativo()
    {
        var enviado = await EnviadoAsync();
        Assert.Equal(["ajuste"], await CamposAsync(await DevolverAsync(enviado, "Desconto", -80.01m)));

        var devolvido = await LerAsync(await DevolverAsync(enviado, "Desconto", -5m));

        Assert.Equal(75m, devolvido.Total);
        Assert.Equal(-5m, (await ResumoAsync(enviado.Id)).Ajuste);
        var reenviado = await LerAsync(await EnviarAsync(devolvido));
        var denovo = await LerAsync(await DevolverAsync(reenviado, "Sem ajuste novo, fica o anterior"));
        var mais = await LerAsync(await DevolverAsync(await LerAsync(await EnviarAsync(denovo)), "Acréscimo", 10m));
        Assert.Equal((75m, 90m), (denovo.Total, mais.Total));
        await LerAsync(await AceitarAsync(await LerAsync(await EnviarAsync(mais))));
        Assert.Equal(90m, await _api.NoBancoAsync(b => b.ContasReceber.SumAsync(c => c.Valor)));
    }

    [Fact]
    public async Task Oito_aceites_ao_mesmo_tempo_gravam_uma_vez_so()
    {
        var enviado = await EnviadoAsync(quantidade: 2);

        var respostas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => AceitarAsync(enviado)));

        foreach (var resposta in respostas) Assert.Equal("aguardando_sinal", (await LerAsync(resposta)).Situacao);
        await ConfereAceiteAsync(enviado.Id);
    }

    [Fact]
    public async Task Ficha_e_custo_mudados_depois_nao_mexem_no_pedido_aceito()
    {
        var enviado = await EnviadoAsync();
        await LerAsync(await AceitarAsync(enviado));
        await _api.NoBancoAsync(async b =>
        {
            await b.Insumos.ExecuteUpdateAsync(s => s.SetProperty(i => i.CustoUnitario, 99m));
            await b.Fichas.Where(f => f.Id == _ficha).ExecuteUpdateAsync(s => s.SetProperty(f => f.Vigente, false));
            return true;
        });

        var custos = await _api.NoBancoAsync(b => b.ItemConsumos.Select(c => c.CustoUnitario).Order().ToListAsync());

        Assert.Equal([0.25m, 0.8m, 1.5m], custos);
    }

    [Fact]
    public async Task Transicoes_fora_da_tabela_sao_recusadas_sem_gravar()
    {
        var rascunho = await RascunhoAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await AceitarAsync(rascunho)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await DevolverAsync(rascunho, "x")).StatusCode);

        var enviado = await LerAsync(await EnviarAsync(rascunho));
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAsync(enviado)).StatusCode);

        var aceito = await LerAsync(await AceitarAsync(enviado));
        Assert.Equal(HttpStatusCode.Conflict, (await EnviarAsync(aceito)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await DevolverAsync(aceito, "x")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AceitarAsync(aceito with { Id = Guid.NewGuid() })).StatusCode);
        Assert.Equal(3, await _api.NoBancoAsync(b => b.Historicos.CountAsync(h => h.PedidoId == aceito.Id)));
    }

    [Fact]
    public async Task O_banco_recusa_mudar_a_versao_aceita()
    {
        var enviado = await EnviadoAsync();
        await LerAsync(await AceitarAsync(enviado));
        var (versao, item) = await _api.NoBancoAsync(async b =>
        {
            var v = await b.PedidoVersoes.Include(x => x.Itens).SingleAsync(x => x.PedidoId == enviado.Id);
            return (v.Id, v.Itens[0].Id);
        });

        FormattableString[] tentativas =
        [
            $"UPDATE pedido_versao SET total = 1 WHERE id = {versao}",
            $"UPDATE pedido_versao SET aceito_papeleiro_em = NULL WHERE id = {versao}",
            $"UPDATE item_versao SET quantidade = 9 WHERE id = {item}",
            $"DELETE FROM item_versao WHERE id = {item}",
            $"INSERT INTO item_versao (versao_id, modelo_id, sequencia, modelo_copia, grossura_mm, preco_unitario) VALUES ({versao}, {_modelo}, 2, '{{}}', 1, 1)",
            $"UPDATE item_opcao SET acrescimo = 0 WHERE item_id = {item}",
            $"UPDATE item_consumo SET quantidade = 1 WHERE item_id = {item}",
            $"DELETE FROM item_consumo WHERE item_id = {item}",
        ];
        foreach (var sql in tentativas)
        {
            var erro = await Assert.ThrowsAsync<PostgresException>(() => _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(sql)));
            Assert.Equal("A versão aceita do pedido não muda.", erro.MessageText);
        }
    }

    [Fact]
    public async Task Estoque_recebe_403_em_todas_as_rotas_novas()
    {
        var estoque = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Edu", "edu@exemplo.com", "estoque"));
        var id = Guid.NewGuid();

        HttpResponseMessage[] respostas =
        [
            await estoque.GetAsync(Papelaria),
            await estoque.PatchAsJsonAsync(Papelaria, new { }),
            await estoque.GetAsync($"{Rota}/{id}/resumo"),
            await estoque.PostAsJsonAsync($"{Rota}/{id}/envio", new { }),
            await estoque.PostAsJsonAsync($"{Rota}/{id}/devolucao", new { }),
            await estoque.PostAsJsonAsync($"{Rota}/{id}/aceite", new { }),
        ];

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode));
    }
}
