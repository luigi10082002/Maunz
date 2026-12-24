using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

[Collection(BancoColecao.Nome)]
public sealed class FichasTestes(BancoFixture banco) : IAsyncLifetime
{
    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!, _estoque = null!, _cliente = null!, _anonimo = null!;
    private Guid _modelo, _outroModelo, _opcao, _opcaoDeOutro, _insumo, _insumo2;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Paula", "paula@exemplo.com", "papeleiro"));
        _estoque = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Eva", "eva@exemplo.com", "estoque"));
        _cliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Caio", "caio@exemplo.com", "cliente"));
        _anonimo = _api.CreateClient();
        await _api.NoBancoAsync(async b =>
        {
            var papel = new Papel(Guid.NewGuid(), "Sulfite 90 g", 90, 0.11m);
            var medidas = new MedidasModelo(145m, 215m, 140m, 210m, 96, 1.9m, 16, 8m, 2.5m, 20m, 3m, 190m, 10m);
            var modelo = new Modelo(papel.Id, "A5", null, "caderno", "wire-o", medidas, 49.9m, 7, null, DateTimeOffset.UtcNow);
            var outro = new Modelo(papel.Id, "A6", null, "caderno", "wire-o", medidas, 39.9m, 7, null, DateTimeOffset.UtcNow);
            var parte = new Parte(Guid.NewGuid(), modelo.Id, "elastico", "Elástico", PermissaoParte.Lista, false, 1);
            var parteDeOutro = new Parte(Guid.NewGuid(), outro.Id, "elastico", "Elástico", PermissaoParte.Lista, false, 1);
            var opcao = new Opcao(Guid.NewGuid(), parte.Id, "Com elástico", "{}", 0m, false, true, 1);
            var opcaoDeOutro = new Opcao(Guid.NewGuid(), parteDeOutro.Id, "Com elástico", "{}", 0m, false, true, 1);
            var insumo = new Insumo("Elástico", UnidadeMedida.M, 1m, 0m, null, DateTimeOffset.UtcNow);
            var insumo2 = new Insumo("Arame", UnidadeMedida.Un, 1m, 0m, null, DateTimeOffset.UtcNow);
            b.AddRange(papel, modelo, outro, parte, parteDeOutro, opcao, opcaoDeOutro, insumo, insumo2);
            await b.SaveChangesAsync();
            (_modelo, _outroModelo, _opcao, _opcaoDeOutro, _insumo, _insumo2) = (modelo.Id, outro.Id, opcao.Id, opcaoDeOutro.Id, insumo.Id, insumo2.Id);
            return 0;
        });
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private string RotaFichas(Guid? modelo = null) => $"/api/v1/modelos/{modelo ?? _modelo}/fichas";

    private FichaItemEntrada Fixo(Guid? insumo = null, decimal quantidade = 2m, Guid? opcao = null) =>
        new(insumo ?? _insumo, opcao is null ? "base" : "opcao", opcao, quantidade, null);

    private FichaItemEntrada PorFormula(string formula = "corte_elastico", Guid? insumo = null) => new(insumo ?? _insumo, "base", null, null, formula);

    private async Task<FichaResposta> CriarAsync(Guid? modelo = null, params FichaItemEntrada[] itens)
    {
        var r = await _papeleiro.PostAsJsonAsync(RotaFichas(modelo), new FichaEntrada("obs", [.. itens.Length == 0 ? [Fixo()] : itens]));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<FichaResposta>())!;
    }

    private static async Task<Dictionary<string, string[]>> ErrosAsync(HttpResponseMessage resposta)
    {
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }

    private Task<HttpResponseMessage> Enviar(params FichaItemEntrada[]? itens) =>
        _papeleiro.PostAsJsonAsync(RotaFichas(), new FichaEntrada(null, itens is null ? null : [.. itens]));

    private Task<HttpResponseMessage> Vigencia(Guid ficha) => _papeleiro.PostAsync($"/api/v1/fichas/{ficha}/vigencia", null);

    // CA71
    [Fact]
    public async Task Ficha_com_consumo_fixo_nasce_nao_vigente_com_numero_1_e_aparece_na_lista()
    {
        var r = await _papeleiro.PostAsJsonAsync(RotaFichas(), new FichaEntrada("  primeira ", [Fixo(quantidade: 1.25m), Fixo(_insumo2, 3m, _opcao)]));

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var ficha = (await r.Content.ReadFromJsonAsync<FichaResposta>())!;
        Assert.Equal(1, ficha.Numero);
        Assert.False(ficha.Vigente);
        Assert.Equal("primeira", ficha.Observacao);
        Assert.Equal(2, ficha.Itens.Count);
        var fixo = ficha.Itens.Single(i => i.OpcaoId is null);
        Assert.Equal(("base", "fixo", 1.25m, null), (fixo.Origem, fixo.Tipo, fixo.Quantidade, fixo.Formula));
        Assert.Equal("opcao", ficha.Itens.Single(i => i.OpcaoId == _opcao).Origem);
        var lista = (await _papeleiro.GetFromJsonAsync<ListaPaginada<FichaResposta>>(RotaFichas()))!;
        Assert.Equal(1, lista.Total);
        Assert.Equal(2, lista.Itens[0].Itens.Count);
    }

    // CA72
    [Fact]
    public async Task Item_com_formula_guarda_so_o_nome()
    {
        var ficha = await CriarAsync(null, PorFormula());

        var item = Assert.Single(ficha.Itens);
        Assert.Equal(("formula", "corte_elastico", null), (item.Tipo, item.Formula, item.Quantidade));
        var gravado = await _api.NoBancoAsync(b => b.FichaItens.SingleAsync());
        Assert.Equal(("corte_elastico", (decimal?)null, TipoConsumo.Formula), (gravado.Formula, gravado.Quantidade, gravado.TipoConsumo));
    }

    // CA73
    [Fact]
    public async Task Formula_desconhecida_devolve_422_com_a_lista_das_validas()
    {
        var r = await Enviar(PorFormula("corte_magico"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        var erro = Assert.Single((await ErrosAsync(r))["itens[0].formula"]);
        Assert.Contains("corte_elastico", erro);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Fichas.CountAsync()));
    }

    [Fact]
    public async Task Formula_em_unidade_diferente_da_do_insumo_devolve_422()
    {
        var r = await Enviar(PorFormula(insumo: _insumo2));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        var erro = Assert.Single((await ErrosAsync(r))["itens[0].formula"]);
        Assert.Matches("^A fórmula Corte do elástico calcula em metros, mas o insumo é medido em \\w+\\.$", erro);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Fichas.CountAsync()));
    }

    [Fact]
    public async Task Itens_invalidos_devolvem_422_por_campo_e_nada_e_gravado()
    {
        async Task<Dictionary<string, string[]>> Erros(params FichaItemEntrada[]? itens)
        {
            var r = await Enviar(itens);
            Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
            return await ErrosAsync(r);
        }

        Assert.Contains("itens", (await Erros(null)).Keys);
        Assert.Contains("itens", (await Erros()).Keys);
        Assert.Contains("itens[0].quantidade", (await Erros(Fixo(quantidade: 0m))).Keys);
        Assert.Contains("itens[0].quantidade", (await Erros(Fixo(quantidade: -1m))).Keys);
        Assert.Contains("itens[0].quantidade", (await Erros(Fixo(quantidade: 1.2345m))).Keys);
        Assert.Contains("itens[0].quantidade", (await Erros(new FichaItemEntrada(_insumo, "base", null, 1m, "corte_elastico"))).Keys);
        Assert.Contains("itens[0].quantidade", (await Erros(new FichaItemEntrada(_insumo, "base", null, null, null))).Keys);
        Assert.Contains("itens[0].insumoId", (await Erros(new FichaItemEntrada(null, "base", null, 1m, null))).Keys);
        Assert.Contains("itens[0].origem", (await Erros(new FichaItemEntrada(_insumo, "outra", null, 1m, null))).Keys);
        Assert.Contains("itens[0].opcaoId", (await Erros(new FichaItemEntrada(_insumo, "base", _opcao, 1m, null))).Keys);
        Assert.Contains("itens[0].opcaoId", (await Erros(new FichaItemEntrada(_insumo, "opcao", null, 1m, null))).Keys);
        Assert.Contains("itens", (await Erros(Fixo(), Fixo(quantidade: 5m))).Keys);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Fichas.CountAsync()));
    }

    [Fact]
    public async Task Item_nulo_na_lista_devolve_422_e_nao_500()
    {
        var r = await _papeleiro.PostAsync(RotaFichas(), new StringContent("{\"itens\":[null]}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Contains("itens", (await ErrosAsync(r)).Keys);
    }

    [Fact]
    public async Task Mesmo_insumo_com_opcoes_diferentes_vale_mas_a_mesma_combinacao_nao()
    {
        await CriarAsync(null, Fixo(), Fixo(_insumo, 1m, _opcao));

        var repetida = await Enviar(Fixo(_insumo, 1m, _opcao), Fixo(_insumo, 2m, _opcao));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, repetida.StatusCode);
        Assert.Contains("itens", (await ErrosAsync(repetida)).Keys);
    }

    [Fact]
    public async Task Insumo_inexistente_ou_excluido_e_opcao_de_outro_modelo_devolvem_422_no_item()
    {
        var excluido = await _api.NoBancoAsync(async b =>
        {
            var i = new Insumo("Velho", UnidadeMedida.Un, 1m, 0m, null, DateTimeOffset.UtcNow);
            i.Excluir(null, DateTimeOffset.UtcNow);
            b.Add(i);
            await b.SaveChangesAsync();
            return i.Id;
        });

        var r = await Enviar(Fixo(Guid.NewGuid()), Fixo(excluido), Fixo(_insumo, 1m, _opcaoDeOutro), Fixo(_insumo, 1m, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        var erros = await ErrosAsync(r);
        Assert.Contains("itens[0].insumoId", erros.Keys);
        Assert.Contains("itens[1].insumoId", erros.Keys);
        Assert.Contains("itens[2].opcaoId", erros.Keys);
        Assert.Contains("itens[3].opcaoId", erros.Keys);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Fichas.CountAsync()));
    }

    // CA75
    [Fact]
    public async Task Ficha_nova_recebe_o_proximo_numero_e_a_antiga_nao_muda()
    {
        var primeira = await CriarAsync(null, Fixo(quantidade: 2m));
        await Vigencia(primeira.Id);
        var antes = await _api.NoBancoAsync(b => b.Fichas.AsNoTracking().SingleAsync(f => f.Id == primeira.Id));

        var segunda = await CriarAsync(null, Fixo(quantidade: 9m));

        Assert.Equal(2, segunda.Numero);
        Assert.False(segunda.Vigente);
        var lista = (await _papeleiro.GetFromJsonAsync<ListaPaginada<FichaResposta>>(RotaFichas()))!;
        Assert.Equal([2, 1], lista.Itens.Select(f => f.Numero));
        var velha = lista.Itens[1];
        Assert.True(velha.Vigente);
        Assert.Equal(2m, Assert.Single(velha.Itens).Quantidade);
        Assert.Equal((antes.Versao, antes.AtualizadoEm), (velha.Versao, velha.AtualizadoEm));
        // tornar a nova vigente tira a vigência da antiga, sem tocar nos itens dela
        await Vigencia(segunda.Id);
        var depois = (await _papeleiro.GetFromJsonAsync<ListaPaginada<FichaResposta>>(RotaFichas()))!.Itens[1];
        Assert.False(depois.Vigente);
        Assert.Equal(velha.Itens, depois.Itens);
        Assert.Equal(velha.Observacao, depois.Observacao);
        // outro modelo começa em 1
        Assert.Equal(1, (await CriarAsync(_outroModelo)).Numero);
    }

    [Fact]
    public async Task Nao_ha_rota_para_editar_ficha()
    {
        var ficha = await CriarAsync();

        foreach (var metodo in new[] { HttpMethod.Patch, HttpMethod.Put, HttpMethod.Delete })
        {
            var r = await _papeleiro.SendAsync(new HttpRequestMessage(metodo, $"/api/v1/fichas/{ficha.Id}") { Content = JsonContent.Create(new { }) });
            Assert.True(r.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed);
        }
    }

    // CA74
    [Fact]
    public async Task Tornar_vigente_troca_a_anterior_e_so_uma_fica_vigente()
    {
        var a = await CriarAsync();
        var b = await CriarAsync();

        var ra = await Vigencia(a.Id);
        Assert.Equal(HttpStatusCode.OK, ra.StatusCode);
        Assert.True((await ra.Content.ReadFromJsonAsync<FichaResposta>())!.Vigente);
        Assert.Equal(HttpStatusCode.OK, (await Vigencia(b.Id)).StatusCode);

        var vigentes = await _api.NoBancoAsync(db => db.Fichas.Where(f => f.Vigente).Select(f => f.Id).ToListAsync());
        Assert.Equal([b.Id], vigentes);
        // outro modelo tem a sua própria vigente
        var c = await CriarAsync(_outroModelo);
        await Vigencia(c.Id);
        Assert.Equal(2, await _api.NoBancoAsync(db => db.Fichas.CountAsync(f => f.Vigente)));
    }

    // CA76
    [Fact]
    public async Task Repetir_a_vigencia_nao_tem_efeito_novo_nem_linha_na_auditoria()
    {
        var ficha = await CriarAsync();
        await Vigencia(ficha.Id);
        Task<(int Linhas, int Versao)> Estado() => _api.NoBancoAsync(async db =>
            (await db.Auditorias.CountAsync(a => a.RegistroId == ficha.Id), (await db.Fichas.AsNoTracking().SingleAsync(f => f.Id == ficha.Id)).Versao));
        var antes = await Estado();

        var repetida = await Vigencia(ficha.Id);

        Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);
        Assert.Equal(antes, await Estado());
        Assert.Equal((2, 2), antes); // criou + alterou
        var campos = await _api.NoBancoAsync(db => db.Auditorias.Where(a => a.RegistroId == ficha.Id && a.Acao == AcaoAuditoria.Alterou).Select(a => a.Alteracoes).SingleAsync());
        Assert.Contains("vigente", campos);
        Assert.DoesNotContain("obs", campos);
    }

    [Fact]
    public async Task Trocas_de_vigencia_ao_mesmo_tempo_dao_certo_e_deixam_so_uma_vigente()
    {
        var fichas = new List<FichaResposta>();
        for (var i = 0; i < 4; i++) fichas.Add(await CriarAsync());

        var respostas = await Task.WhenAll(fichas.Concat(fichas).Select(f => Task.Run(() => Vigencia(f.Id))));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1, await _api.NoBancoAsync(db => db.Fichas.CountAsync(f => f.Vigente)));
    }

    [Fact]
    public async Task Criacoes_ao_mesmo_tempo_dao_certo_e_numeram_em_sequencia()
    {
        var respostas = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() => Enviar(Fixo()))));

        Assert.All(respostas, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var numeros = await _api.NoBancoAsync(db => db.Fichas.Select(f => (int)f.Numero).ToListAsync());
        Assert.Equal(Enumerable.Range(1, 8), numeros.Order());
    }

    [Fact]
    public async Task Modelo_ou_ficha_inexistente_ou_excluido_devolve_404()
    {
        var fichaDoExcluido = await CriarAsync(_outroModelo);
        var excluido = await _api.NoBancoAsync(async b =>
        {
            var m = await b.Modelos.SingleAsync(x => x.Id == _outroModelo);
            m.Excluir(null, DateTimeOffset.UtcNow);
            await b.SaveChangesAsync();
            return m.Id;
        });
        Assert.Equal(HttpStatusCode.NotFound, (await Vigencia(fichaDoExcluido.Id)).StatusCode);

        foreach (var modelo in new[] { Guid.NewGuid(), excluido })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await _papeleiro.GetAsync(RotaFichas(modelo))).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await _papeleiro.PostAsJsonAsync(RotaFichas(modelo), new FichaEntrada(null, [Fixo()]))).StatusCode);
        }
        Assert.Equal(HttpStatusCode.NotFound, (await Vigencia(Guid.NewGuid())).StatusCode);
    }

    [Fact]
    public async Task Lista_pagina_e_limita_o_tamanho()
    {
        for (var i = 0; i < 3; i++) await CriarAsync();

        var pagina = (await _papeleiro.GetFromJsonAsync<ListaPaginada<FichaResposta>>($"{RotaFichas()}?pagina=2&tamanho=2"))!;
        Assert.Equal((3, 2, 2), (pagina.Total, pagina.Pagina, pagina.Tamanho));
        Assert.Equal([1], pagina.Itens.Select(f => f.Numero));
        Assert.Equal(100, (await _papeleiro.GetFromJsonAsync<ListaPaginada<FichaResposta>>($"{RotaFichas()}?tamanho=5000"))!.Tamanho);
    }

    [Fact]
    public async Task So_o_papeleiro_acessa_as_fichas()
    {
        var ficha = await CriarAsync();
        var corpo = new FichaEntrada(null, [Fixo()]);

        foreach (var (cliente, esperado) in new[] { (_anonimo, HttpStatusCode.Unauthorized), (_cliente, HttpStatusCode.Forbidden), (_estoque, HttpStatusCode.Forbidden) })
        {
            Assert.Equal(esperado, (await cliente.GetAsync(RotaFichas())).StatusCode);
            Assert.Equal(esperado, (await cliente.PostAsJsonAsync(RotaFichas(), corpo)).StatusCode);
            Assert.Equal(esperado, (await cliente.PostAsync($"/api/v1/fichas/{ficha.Id}/vigencia", null)).StatusCode);
        }
    }

    [Fact]
    public async Task Auditoria_da_ficha_guarda_so_ids_e_nomes_de_campos()
    {
        var ficha = await CriarAsync();
        await Vigencia(ficha.Id);

        var linhas = await _api.NoBancoAsync(db => db.Auditorias.Where(a => a.RegistroId == ficha.Id).OrderBy(a => a.CriadoEm).ThenBy(a => a.Id).ToListAsync());
        Assert.Equal([AcaoAuditoria.Criou, AcaoAuditoria.Alterou], linhas.Select(l => l.Acao));
        Assert.All(linhas, l => Assert.Equal("ficha_tecnica", l.Tabela));
        Assert.Equal(["vigente"], JsonDocument.Parse(linhas[1].Alteracoes!).RootElement.GetProperty("campos").EnumerateArray().Select(c => c.GetString()));
    }
}
