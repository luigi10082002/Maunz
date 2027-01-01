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
public sealed class ModelosTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/modelos";
    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!, _cliente = null!, _anonimo = null!;
    private Guid _papel;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Paula", "paula@exemplo.com", "papeleiro"));
        _cliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Caio", "caio@exemplo.com", "cliente"));
        _anonimo = _api.CreateClient();
        _papel = await _api.NoBancoAsync(async b =>
        {
            var p = new Papel(Guid.NewGuid(), "Sulfite 90 g", 90, 0.1m);
            b.Add(p);
            await b.SaveChangesAsync();
            return p.Id;
        });
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private ModeloEntrada Novo(string nome = "Caderno A5", bool? publicado = null, int? versao = null) =>
        new(nome, "Wire-o", null, null, _papel, new MedidasEntrada(145m, 215m, 140m, 210m, 96, 1.9m, 16, 8m, 2.5m, 20m, 3m, 190m, 10m), 49.9m, 7, publicado, versao);

    private async Task<ModeloResposta> CriarAsync(string nome = "Caderno A5")
    {
        var r = await _papeleiro.PostAsJsonAsync(Rota, Novo(nome));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<ModeloResposta>())!;
    }

    private static OpcaoEntrada Opcao(string nome, bool padrao = false, bool? ativo = null, Guid? id = null) =>
        new(id, nome, JsonDocument.Parse("{\"cor\":\"#fff\"}").RootElement, 1.5m, padrao, ativo);

    private static AreaEntrada AreaTexto(params Guid[] fontes) =>
        new("frente", "texto", 10m, 20m, 100m, 50m, true, false, 3, 30, 4m, 12m, [.. fontes]);

    private static ParteEntrada Parte(string codigo, string permissao, List<OpcaoEntrada>? opcoes = null, AreaEntrada? area = null, Guid? id = null) =>
        new(id, codigo, codigo.ToUpperInvariant(), permissao, true, opcoes, area);

    /// <summary>Versão atual no banco (1 se o modelo não existe), para os PUT, que exigem a versão.</summary>
    private Task<int> VersaoAsync(Guid modelo) =>
        _api.NoBancoAsync(async b => await b.Modelos.IgnoreQueryFilters().Where(m => m.Id == modelo).Select(m => m.Versao).SingleOrDefaultAsync() is var v and > 0 ? v : 1);

    private async Task<HttpResponseMessage> Partes(Guid modelo, params ParteEntrada[] partes) =>
        await _papeleiro.PutAsJsonAsync($"{Rota}/{modelo}/partes", new PartesEntrada([.. partes], await VersaoAsync(modelo)));

    private async Task<ModeloResposta> LerAsync(HttpClient c, Guid id) => (await c.GetFromJsonAsync<ModeloResposta>($"{Rota}/{id}"))!;

    private async Task<Guid> FonteAsync(string nome) => await _api.NoBancoAsync(async b =>
    {
        var f = new Fonte(Guid.NewGuid(), nome, $"{nome}.woff2", "OFL");
        b.Add(f);
        await b.SaveChangesAsync();
        return f.Id;
    });

    private static async Task<Dictionary<string, string[]>> ErrosAsync(HttpResponseMessage r)
    {
        using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }

    private static string Json(object o) => JsonSerializer.Serialize(o);

    // CA231
    [Fact]
    public async Task catalogo_publico_sem_custo()
    {
        var fonte = await FonteAsync("manuscrita");
        await FonteAsync("sem uso");
        var modelo = await CriarAsync();
        Assert.Equal(HttpStatusCode.OK, (await Partes(modelo.Id, Parte("cor", "lista", [Opcao("Branco", padrao: true)], AreaTexto(fonte)))).StatusCode);
        var publicar = await _papeleiro.PatchAsJsonAsync($"{Rota}/{modelo.Id}", Novo(publicado: true, versao: await VersaoAsync(modelo.Id)));
        Assert.Equal(HttpStatusCode.OK, publicar.StatusCode);

        var lista = await _anonimo.GetStringAsync(Rota);
        var detalhe = await _anonimo.GetStringAsync($"{Rota}/{modelo.Id}");
        var visto = JsonSerializer.Deserialize<ModeloResposta>(detalhe, JsonSerializerOptions.Web)!;

        Assert.Equal(new PapelDoModelo(_papel, "Sulfite 90 g", 90, 0.1m), visto.Papel);
        Assert.Equal([new FonteResposta(fonte, "manuscrita", "/fontes/capa/manuscrita.woff2")], visto.Fontes);
        foreach (var json in new[] { lista, detalhe })
            foreach (var interno in new[] { "custo", "ficha", "insumo", "fornecedor", "arquivo", "licenca" })
                Assert.DoesNotContain(interno, json, StringComparison.OrdinalIgnoreCase);
    }

    // CA64
    [Fact]
    public async Task Modelo_novo_nasce_em_rascunho_fora_da_lista_publica()
    {
        var r = await _papeleiro.PostAsJsonAsync(Rota, Novo(publicado: true));
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var criado = (await r.Content.ReadFromJsonAsync<ModeloResposta>())!;
        Assert.False(criado.Publicado);
        Assert.Equal("caderno", criado.TipoPeca);

        Assert.Empty((await _anonimo.GetFromJsonAsync<ListaPaginada<ModeloResumo>>(Rota))!.Itens);
        Assert.Equal(HttpStatusCode.NotFound, (await _anonimo.GetAsync($"{Rota}/{criado.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _cliente.GetAsync($"{Rota}/{criado.Id}")).StatusCode);
        Assert.Single((await _papeleiro.GetFromJsonAsync<ListaPaginada<ModeloResumo>>($"{Rota}?publicado=false"))!.Itens);
        Assert.Empty((await _papeleiro.GetFromJsonAsync<ListaPaginada<ModeloResumo>>($"{Rota}?publicado=true"))!.Itens);
        Assert.Equal(criado.Id, (await LerAsync(_papeleiro, criado.Id)).Id);
    }

    [Fact]
    public async Task Dados_invalidos_papel_inexistente_e_versao_antiga_seguem_o_molde_dos_cadastros()
    {
        var ruim = Novo("") with { Medidas = Novo().Medidas! with { LarguraCapaMm = 0m, Folhas = null }, PrecoBase = -1m };
        var r = await _papeleiro.PostAsJsonAsync(Rota, ruim);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        Assert.Equal(["medidas.folhas", "medidas.larguraCapaMm", "medidas.larguraMioloMm", "nome", "precoBase"], (await ErrosAsync(r)).Keys.Order());
        var semPapel = await _papeleiro.PostAsJsonAsync(Rota, Novo() with { PapelId = Guid.NewGuid() });
        Assert.Contains("papelId", (await ErrosAsync(semPapel)).Keys);

        var m = await CriarAsync();
        var editado = await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo("Novo nome", versao: 1) with { PrecoBase = 60m });
        Assert.Equal(HttpStatusCode.OK, editado.StatusCode);
        var lido = (await editado.Content.ReadFromJsonAsync<ModeloResposta>())!;
        Assert.Equal(("Novo nome", 60m, 2), (lido.Nome, lido.PrecoBase, lido.Versao));
        Assert.Equal(HttpStatusCode.Conflict, (await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo(versao: 1))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo())).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _papeleiro.DeleteAsync($"{Rota}/{m.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _papeleiro.DeleteAsync($"{Rota}/{m.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _papeleiro.GetAsync($"{Rota}/{m.Id}")).StatusCode);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Modelos.IgnoreQueryFilters().CountAsync(x => x.Id == m.Id && x.ExcluidoEm != null)));
    }

    // CA65
    [Fact]
    public async Task Mensagens_de_medida_concordam_e_opcao_sem_valor_e_nomeada()
    {
        var ruim = Novo() with { Medidas = Novo().Medidas! with { LadoFuroMm = null, LarguraCapaMm = null } };
        var medidas = await ErrosAsync(await _papeleiro.PostAsJsonAsync(Rota, ruim));
        Assert.Equal("O lado do furo é obrigatório.", medidas["medidas.ladoFuroMm"][0]);
        Assert.Equal("A largura da capa é obrigatória.", medidas["medidas.larguraCapaMm"][0]);

        var modelo = await CriarAsync();
        var opcoes = await ErrosAsync(await Partes(modelo.Id, new ParteEntrada(null, "cor", "Cor", "lista", true, [new(null, "Azul", null, 0m, false)], null)));
        Assert.Equal("Falta dizer como a opção \"Azul\" aparece no 3D.", opcoes["partes[0].opcoes[0].valor"][0]);
    }

    [Fact]
    public async Task Cor_da_capa_grava_no_formato_do_codigo_e_recusa_o_que_o_3d_nao_entende()
    {
        var modelo = await CriarAsync("Formato");
        OpcaoEntrada Com(string valor) => new(null, "Azul", JsonDocument.Parse(valor).RootElement, 0m, true);

        var erros = await ErrosAsync(await Partes(modelo.Id, new ParteEntrada(null, "cor", "Cor", "lista", true, [Com("\"azul\"")], null)));
        Assert.Equal("A opção \"Azul\" não diz como aparece no 3D. Escolha a cor no seletor.", erros["partes[0].opcoes[0].valor"][0]);

        var salvo = await (await Partes(modelo.Id, new ParteEntrada(null, "cor", "Cor", "lista", true, [Com("\"#2b4c7e\"")], null))).Content.ReadFromJsonAsync<ModeloResposta>();
        Assert.Equal("#2b4c7e", salvo!.Partes[0].Opcoes[0].Valor.GetProperty("cor").GetString());
    }

    [Fact]
    public async Task Publicar_sem_o_que_falta_devolve_422_listando_tudo_e_completo_publica()
    {
        var m = await CriarAsync();
        var vazio = await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo(publicado: true, versao: 1));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, vazio.StatusCode);
        Assert.Equal(["Cadastre ao menos uma parte."], (await ErrosAsync(vazio))["publicado"]);

        var fonte = await FonteAsync("Lato");
        await Partes(m.Id, Parte("cor", "lista", [Opcao("Azul")]), Parte("textos", "livre"), Parte("nome", "fixa", null, AreaTexto()));
        var incompleto = await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo(publicado: true, versao: 2));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, incompleto.StatusCode);
        Assert.Equal(
            ["A área de texto da parte \"NOME\" precisa de ao menos uma fonte.", "A parte \"COR\" precisa de uma opção padrão ativa.", "A parte \"TEXTOS\" precisa de uma área personalizável."],
            (await ErrosAsync(incompleto))["publicado"].Order());
        Assert.False((await LerAsync(_papeleiro, m.Id)).Publicado);

        var completo = await Partes(m.Id, Parte("cor", "lista", [Opcao("Azul", padrao: true)]), Parte("textos", "livre", null, AreaTexto(fonte)));
        var versao = (await completo.Content.ReadFromJsonAsync<ModeloResposta>())!.Versao;
        var publicado = await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo(publicado: true, versao: versao));
        Assert.Equal(HttpStatusCode.OK, publicado.StatusCode);
        Assert.Single((await _anonimo.GetFromJsonAsync<ListaPaginada<ModeloResumo>>(Rota))!.Itens);
        Assert.Equal(2, (await LerAsync(_anonimo, m.Id)).Partes.Count);

        // Publicado não pode ficar incompleto por um PUT de partes.
        var quebra = await Partes(m.Id, Parte("textos", "livre"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, quebra.StatusCode);
        Assert.Equal(2, (await LerAsync(_papeleiro, m.Id)).Partes.Count);
    }

    // CA66
    [Fact]
    public async Task Put_de_partes_e_get_devolvem_a_mesma_estrutura_e_preservam_os_ids()
    {
        var m = await CriarAsync();
        var fonteB = await FonteAsync("B");
        var fonteA = await FonteAsync("A");
        var enviado = await Partes(m.Id,
            Parte("cor", "lista", [Opcao("Azul", padrao: true), Opcao("Rosa")]),
            Parte("textos", "livre", null, AreaTexto(fonteA, fonteB)));
        Assert.Equal(HttpStatusCode.OK, enviado.StatusCode);
        var resposta = (await enviado.Content.ReadFromJsonAsync<ModeloResposta>())!;

        var lido = await LerAsync(_papeleiro, m.Id);
        Assert.Equal(Json(resposta.Partes), Json(lido.Partes));
        Assert.Equal(["cor", "textos"], lido.Partes.Select(p => p.Codigo));
        Assert.Equal(["Azul", "Rosa"], lido.Partes[0].Opcoes.Select(o => o.Nome));
        Assert.Equal(1.5m, lido.Partes[0].Opcoes[0].Acrescimo);
        Assert.Equal("#fff", lido.Partes[0].Opcoes[0].Valor.GetProperty("cor").GetString());
        Assert.Equal(new[] { fonteA, fonteB }.Order(), lido.Partes[1].Area!.Fontes);

        // Trocar a padrão, renomear e reordenar mantendo os ids.
        var cor = lido.Partes[0];
        var troca = await Partes(m.Id,
            Parte("textos", "livre", null, AreaTexto(fonteB), lido.Partes[1].Id),
            Parte("cor", "lista", [Opcao("Rosa", true, id: cor.Opcoes[1].Id), Opcao("Azul", false, id: cor.Opcoes[0].Id)], null, cor.Id));
        Assert.Equal(HttpStatusCode.OK, troca.StatusCode);
        var depois = await LerAsync(_papeleiro, m.Id);
        Assert.Equal(["textos", "cor"], depois.Partes.Select(p => p.Codigo));
        Assert.Equal(cor.Id, depois.Partes[1].Id);
        Assert.Equal([cor.Opcoes[1].Id, cor.Opcoes[0].Id], depois.Partes[1].Opcoes.Select(o => o.Id));
        Assert.Equal([true, false], depois.Partes[1].Opcoes.Select(o => o.Padrao));
        Assert.Equal([fonteB], depois.Partes[0].Area!.Fontes);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Opcoes.CountAsync(o => o.Padrao)));

        // Opção que saiu e nunca foi usada é apagada; lista vazia limpa tudo.
        await Partes(m.Id, Parte("cor", "lista", [Opcao("Rosa", true, id: cor.Opcoes[1].Id)], null, cor.Id));
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Opcoes.CountAsync()));
        Assert.Equal(HttpStatusCode.OK, (await Partes(m.Id)).StatusCode);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Partes.CountAsync()));
    }

    [Fact]
    public async Task Put_de_partes_recusa_dados_ruins_e_nada_muda()
    {
        var m = await CriarAsync();
        var outro = await CriarAsync("Outro");
        await Partes(outro.Id, Parte("cor", "lista", [Opcao("Azul")]));
        var alheia = (await LerAsync(_papeleiro, outro.Id)).Partes[0];
        await Partes(m.Id, Parte("cor", "lista", [Opcao("Verde")]));

        var r = await Partes(m.Id,
            Parte("cor", "lista", [Opcao("A", true), Opcao("B", true)]),
            Parte("cor", "estranha"),
            Parte("fotos", "livre", null, AreaTexto(Guid.NewGuid()) with { LarguraMm = 500m }),
            Parte("x", "lista", [Opcao("Y", id: alheia.Opcoes[0].Id)], null, alheia.Id));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
        var invalidos = (await ErrosAsync(r)).Keys;
        Assert.Contains("partes", invalidos);
        Assert.Contains("partes[0].opcoes", invalidos);
        Assert.Contains("partes[1].permissao", invalidos);

        var fora = await Partes(m.Id, Parte("fotos", "livre", null, AreaTexto(Guid.NewGuid()) with { LarguraMm = 500m }));
        var erros = await ErrosAsync(fora);
        Assert.Contains("partes[0].area.fontes[0]", erros.Keys);
        Assert.Contains("partes[0].area.larguraMm", erros.Keys);
        var alheias = await ErrosAsync(await Partes(m.Id, Parte("x", "lista", [Opcao("Y", id: alheia.Opcoes[0].Id)], null, alheia.Id)));
        Assert.Contains("partes[0].id", alheias.Keys);
        Assert.Equal(["Verde"], (await LerAsync(_papeleiro, m.Id)).Partes.Single().Opcoes.Select(o => o.Nome));
        Assert.Equal(HttpStatusCode.NotFound, (await Partes(Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _papeleiro.PutAsJsonAsync($"{Rota}/{m.Id}/partes", new PartesEntrada([], 99))).StatusCode);
    }

    // CA69
    [Fact]
    public async Task Opcao_desativada_some_do_catalogo_publico_e_a_linha_continua_no_banco()
    {
        var m = await CriarAsync();
        await Partes(m.Id, Parte("cor", "lista", [Opcao("Azul", true), Opcao("Rosa")]));
        var cor = (await LerAsync(_papeleiro, m.Id)).Partes[0];
        var versao = (await LerAsync(_papeleiro, m.Id)).Versao;
        Assert.Equal(HttpStatusCode.OK, (await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo(publicado: true, versao: versao))).StatusCode);

        await Partes(m.Id, Parte("cor", "lista", [Opcao("Azul", true, id: cor.Opcoes[0].Id), Opcao("Rosa", false, false, cor.Opcoes[1].Id)], null, cor.Id));

        Assert.Equal(["Azul"], (await LerAsync(_anonimo, m.Id)).Partes[0].Opcoes.Select(o => o.Nome));
        Assert.Equal(2, (await LerAsync(_papeleiro, m.Id)).Partes[0].Opcoes.Count);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Opcoes.CountAsync(o => o.Id == cor.Opcoes[1].Id && !o.Ativo)));
    }

    private async Task<(Guid Modelo, ParteResposta Cor)> ModeloComOpcaoEmFichaAsync()
    {
        var m = await CriarAsync();
        await Partes(m.Id, Parte("cor", "lista", [Opcao("Azul", true), Opcao("Rosa")]));
        var cor = (await LerAsync(_papeleiro, m.Id)).Partes[0];
        await _api.NoBancoAsync(async b =>
        {
            var insumo = new Insumo("Tinta", UnidadeMedida.Un, 1m, 0m, null, DateTimeOffset.UtcNow);
            var ficha = new FichaTecnica(m.Id, 1, true, null, null, DateTimeOffset.UtcNow);
            b.AddRange(insumo, ficha);
            await b.SaveChangesAsync();
            b.Add(new FichaTecnicaItem(Guid.NewGuid(), ficha.Id, insumo.Id, OrigemConsumo.Opcao, cor.Opcoes[1].Id, TipoConsumo.Fixo, 1m, null));
            await b.SaveChangesAsync();
            return 0;
        });
        return (m.Id, cor);
    }

    [Fact]
    public async Task Opcao_que_saiu_da_lista_e_ja_esta_numa_ficha_e_desativada_e_a_linha_fica()
    {
        var (modelo, cor) = await ModeloComOpcaoEmFichaAsync();

        var resposta = await Partes(modelo, Parte("cor", "lista", [Opcao("Azul", true, id: cor.Opcoes[0].Id)], null, cor.Id));

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Opcoes.CountAsync(o => o.Id == cor.Opcoes[1].Id && !o.Ativo)));
    }

    [Fact]
    public async Task Parte_que_sai_da_lista_com_opcao_ja_usada_numa_ficha_devolve_422_e_nada_muda()
    {
        var (modelo, cor) = await ModeloComOpcaoEmFichaAsync();

        var resposta = await Partes(modelo);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Contains("partes", (await ErrosAsync(resposta)).Keys);
        Assert.Equal(cor.Id, (await LerAsync(_papeleiro, modelo)).Partes.Single().Id);
        Assert.Equal(2, await _api.NoBancoAsync(b => b.Opcoes.CountAsync()));
    }

    // CA67
    [Fact]
    public async Task Incompatibilidade_com_opcao_de_outro_modelo_ou_par_repetido_devolve_422_e_valida_grava()
    {
        var m = await CriarAsync();
        var outro = await CriarAsync("Outro");
        await Partes(m.Id, Parte("cor", "lista", [Opcao("Azul", true), Opcao("Rosa"), Opcao("Verde")]));
        await Partes(outro.Id, Parte("cor", "lista", [Opcao("Preto", true)]));
        var o = (await LerAsync(_papeleiro, m.Id)).Partes[0].Opcoes.Select(x => x.Id).ToList();
        var alheia = (await LerAsync(_papeleiro, outro.Id)).Partes[0].Opcoes[0].Id;
        async Task<HttpResponseMessage> Enviar(List<IncompatibilidadeEntrada> i, List<DependenciaEntrada>? d = null) =>
            await _papeleiro.PutAsJsonAsync($"{Rota}/{m.Id}/incompatibilidades", new CombinacoesEntrada(i, d ?? [], await VersaoAsync(m.Id)));

        var fora = await Enviar([new(o[0], alheia, "x")]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fora.StatusCode);
        Assert.Contains("incompatibilidades[0].opcaoBId", (await ErrosAsync(fora)).Keys);
        var repetido = await Enviar([new(o[0], o[1], "x"), new(o[1], o[0], "y")]);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, repetido.StatusCode);
        Assert.Contains("incompatibilidades[1]", (await ErrosAsync(repetido)).Keys);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Enviar([new(o[0], o[1], " ")])).StatusCode);
        Assert.Empty((await LerAsync(_papeleiro, m.Id)).Incompatibilidades);

        var ok = await Enviar([new(o[1], o[0], "Azul não combina com rosa")], [new(o[2], o[0])]);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var lido = await LerAsync(_papeleiro, m.Id);
        Assert.Equal(["Azul não combina com rosa"], lido.Incompatibilidades.Select(i => i.Mensagem));
        Assert.Equal(new HashSet<Guid> { o[0], o[1] }, [lido.Incompatibilidades[0].OpcaoAId, lido.Incompatibilidades[0].OpcaoBId]);
        Assert.Equal([(o[2], o[0])], lido.Dependencias.Select(d => (d.OpcaoId, d.RequerOpcaoId)));
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Incompatibilidades.CountAsync(i => i.OpcaoAId < i.OpcaoBId)));

        Assert.Equal(HttpStatusCode.OK, (await Enviar([])).StatusCode);
        Assert.Empty((await LerAsync(_papeleiro, m.Id)).Incompatibilidades);
    }

    // CA68
    [Fact]
    public async Task Dependencia_circular_direta_ou_por_cadeia_devolve_422()
    {
        var m = await CriarAsync();
        await Partes(m.Id, Parte("cor", "lista", [Opcao("A", true), Opcao("B"), Opcao("C")]));
        var o = (await LerAsync(_papeleiro, m.Id)).Partes[0].Opcoes.Select(x => x.Id).ToList();
        async Task<HttpResponseMessage> Enviar(params (Guid De, Guid Para)[] d) =>
            await _papeleiro.PutAsJsonAsync($"{Rota}/{m.Id}/incompatibilidades", new CombinacoesEntrada([], d.Select(x => new DependenciaEntrada(x.De, x.Para)).ToList(), await VersaoAsync(m.Id)));

        var direta = await Enviar((o[0], o[1]), (o[1], o[0]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, direta.StatusCode);
        Assert.Contains("dependencias[1]", (await ErrosAsync(direta)).Keys);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Enviar((o[0], o[1]), (o[1], o[2]), (o[2], o[0]))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await Enviar((o[0], o[0]))).StatusCode);
        Assert.Empty((await LerAsync(_papeleiro, m.Id)).Dependencias);
        Assert.Equal(HttpStatusCode.OK, (await Enviar((o[0], o[1]), (o[1], o[2]))).StatusCode);
    }

    [Fact]
    public async Task Os_dois_put_exigem_a_versao_422_se_falta_e_409_se_esta_antiga()
    {
        var m = await CriarAsync();
        var partes = $"{Rota}/{m.Id}/partes";
        var combos = $"{Rota}/{m.Id}/incompatibilidades";

        var semPartes = await _papeleiro.PutAsJsonAsync(partes, new PartesEntrada([]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, semPartes.StatusCode);
        Assert.Contains("versao", (await ErrosAsync(semPartes)).Keys);
        var semCombos = await _papeleiro.PutAsJsonAsync(combos, new CombinacoesEntrada([], []));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, semCombos.StatusCode);
        Assert.Contains("versao", (await ErrosAsync(semCombos)).Keys);

        Assert.Equal(HttpStatusCode.OK, (await _papeleiro.PutAsJsonAsync(partes, new PartesEntrada([], 1))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _papeleiro.PutAsJsonAsync(partes, new PartesEntrada([], 1))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _papeleiro.PutAsJsonAsync(combos, new CombinacoesEntrada([], [], 1))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _papeleiro.PutAsJsonAsync(combos, new CombinacoesEntrada([], [], 2))).StatusCode);

        var cabecalho = new HttpRequestMessage(HttpMethod.Put, partes) { Content = JsonContent.Create(new PartesEntrada([])) };
        cabecalho.Headers.TryAddWithoutValidation("If-Match", "\"3\"");
        Assert.Equal(HttpStatusCode.OK, (await _papeleiro.SendAsync(cabecalho)).StatusCode);
    }

    [Fact]
    public async Task Put_de_partes_recusado_em_modelo_publicado_reverte_de_verdade()
    {
        var m = await CriarAsync();
        var fonte = await FonteAsync("Lato");
        await Partes(m.Id, Parte("cor", "lista", [Opcao("Azul", true)]), Parte("textos", "livre", null, AreaTexto(fonte)));
        Assert.Equal(HttpStatusCode.OK, (await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo(publicado: true, versao: await VersaoAsync(m.Id)))).StatusCode);
        var antes = await LerAsync(_papeleiro, m.Id);

        var quebra = await Partes(m.Id, Parte("cor", "lista", [Opcao("Rosa", true), Opcao("Verde")]), Parte("textos", "livre"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, quebra.StatusCode);
        var depois = await LerAsync(_papeleiro, m.Id);
        Assert.Equal(antes.Versao, depois.Versao);
        Assert.Equal(Json(antes.Partes), Json(depois.Partes));
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Opcoes.CountAsync()));
        Assert.Equal(2, await _api.NoBancoAsync(b => b.Partes.CountAsync()));
    }

    [Fact]
    public async Task Cliente_logado_nao_ve_rascunho_nem_opcao_inativa_mas_o_papeleiro_ve()
    {
        var rascunho = await CriarAsync("Rascunho");
        var m = await CriarAsync("Publicado");
        await Partes(m.Id, Parte("cor", "lista", [Opcao("Azul", true), Opcao("Rosa", false, false)]));
        Assert.Equal(HttpStatusCode.OK, (await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo("Publicado", publicado: true, versao: await VersaoAsync(m.Id)))).StatusCode);

        Assert.Equal(["Publicado"], (await _cliente.GetFromJsonAsync<ListaPaginada<ModeloResumo>>($"{Rota}?publicado=false"))!.Itens.Select(i => i.Nome));
        Assert.Equal(HttpStatusCode.NotFound, (await _cliente.GetAsync($"{Rota}/{rascunho.Id}")).StatusCode);
        Assert.Equal(["Azul"], (await LerAsync(_cliente, m.Id)).Partes[0].Opcoes.Select(o => o.Nome));
        Assert.Equal(["Azul", "Rosa"], (await LerAsync(_papeleiro, m.Id)).Partes[0].Opcoes.Select(o => o.Nome));
    }

    [Fact]
    public async Task Auditoria_do_modelo_cita_so_nomes_de_campos_e_das_listas()
    {
        var m = await CriarAsync();
        await Partes(m.Id, Parte("cor", "lista", [Opcao("Azul-secreto", true)]));
        await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo("Nome-sigiloso", versao: await VersaoAsync(m.Id)) with { PrecoBase = 77.77m });
        await _papeleiro.PutAsJsonAsync($"{Rota}/{m.Id}/incompatibilidades", new CombinacoesEntrada([], [], await VersaoAsync(m.Id)));

        var linhas = await _api.NoBancoAsync(b => b.Auditorias.Where(a => a.Tabela == "modelo" && a.RegistroId == m.Id && a.Acao == AcaoAuditoria.Alterou)
            .OrderBy(a => a.CriadoEm).Select(a => a.Alteracoes!).ToListAsync());

        Assert.Equal(3, linhas.Count);
        // Sem depender da ordem: o relógio pode repetir o instante entre gravações seguidas.
        Assert.Contains(linhas, l => l.Contains("partes"));
        Assert.Contains(linhas, l => l.Contains("nome"));
        Assert.Contains(linhas, l => l.Contains("incompatibilidades") && l.Contains("dependencias"));
        Assert.All(linhas, l => Assert.DoesNotContain("sigiloso", l));
        Assert.All(linhas, l => Assert.DoesNotContain("secreto", l));
        Assert.All(linhas, l => Assert.DoesNotContain("77", l));
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[1,")]
    public async Task Corpo_malformado_ou_vazio_devolve_400_em_modelos_e_em_cadastros_antigos(string corpo)
    {
        foreach (var rota in new[] { Rota, "/api/v1/clientes", "/api/v1/insumos" })
        {
            var resposta = await _papeleiro.PostAsync(rota, new StringContent(corpo, System.Text.Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        }
    }

    [Fact]
    public async Task Item_nulo_nas_listas_devolve_422_no_campo_em_vez_de_500()
    {
        var m = await CriarAsync();
        var versao = await VersaoAsync(m.Id);
        async Task<HttpResponseMessage> Put(string rota, string json) =>
            await _papeleiro.PutAsync($"{Rota}/{m.Id}/{rota}", new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        var combos = await Put("incompatibilidades", $"{{\"incompatibilidades\":[null],\"dependencias\":[null],\"versao\":{versao}}}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, combos.StatusCode);
        Assert.Equal(["dependencias", "incompatibilidades"], (await ErrosAsync(combos)).Keys.Order());
        var partes = await Put("partes", $"{{\"partes\":[null],\"versao\":{versao}}}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, partes.StatusCode);
        Assert.Contains("partes", (await ErrosAsync(partes)).Keys);
        var opcoes = await Put("partes", $"{{\"partes\":[{{\"codigo\":\"cor\",\"nome\":\"Cor\",\"permissao\":\"lista\",\"opcoes\":[null]}}],\"versao\":{versao}}}");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, opcoes.StatusCode);

        var insumo = await (await _papeleiro.PostAsJsonAsync("/api/v1/insumos", new InsumoEntrada("Fita", "m", 1m, 1m))).Content.ReadFromJsonAsync<InsumoResposta>();
        var fornecedores = await _papeleiro.PutAsync($"/api/v1/insumos/{insumo!.Id}/fornecedores", new StringContent("{\"fornecedores\":[null],\"versao\":1}", System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fornecedores.StatusCode);
        Assert.Contains("fornecedores", (await ErrosAsync(fornecedores)).Keys);
    }

    [Fact]
    public async Task Pagina_enorme_devolve_200_com_lista_vazia_em_modelos_e_em_cadastros_antigos()
    {
        await CriarAsync();
        foreach (var rota in new[] { Rota, "/api/v1/clientes", "/api/v1/insumos" })
        {
            var resposta = await _papeleiro.GetAsync($"{rota}?pagina=999999999");
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
            Assert.Equal(0, doc.RootElement.GetProperty("itens").GetArrayLength());
        }
    }

    [Fact]
    public async Task Miolo_maior_que_a_capa_devolve_422_no_campo_no_post_e_no_patch()
    {
        var grande = Novo().Medidas! with { LarguraMioloMm = 146m, AlturaMioloMm = 216m };
        var post = await _papeleiro.PostAsJsonAsync(Rota, Novo() with { Medidas = grande });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, post.StatusCode);
        Assert.Equal(["medidas.alturaMioloMm", "medidas.larguraMioloMm"], (await ErrosAsync(post)).Keys.Order());

        var m = await CriarAsync();
        var patch = await _papeleiro.PatchAsJsonAsync($"{Rota}/{m.Id}", Novo(versao: 1) with { Medidas = grande });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, patch.StatusCode);
        Assert.Equal(["medidas.alturaMioloMm", "medidas.larguraMioloMm"], (await ErrosAsync(patch)).Keys.Order());
        var igual = Novo().Medidas! with { LarguraMioloMm = 145m, AlturaMioloMm = 215m };
        Assert.Equal(HttpStatusCode.Created, (await _papeleiro.PostAsJsonAsync(Rota, Novo("Igual") with { Medidas = igual })).StatusCode);
    }

    // CA70
    [Fact]
    public async Task Sem_login_a_lista_responde_200_o_post_401_e_cliente_no_post_403()
    {
        Assert.Equal(HttpStatusCode.OK, (await _anonimo.GetAsync(Rota)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _cliente.GetAsync(Rota)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonimo.PostAsJsonAsync(Rota, Novo())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _cliente.PostAsJsonAsync(Rota, Novo())).StatusCode);
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await _cliente.PutAsJsonAsync($"{Rota}/{id}/partes", new PartesEntrada([], 1))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _anonimo.DeleteAsync($"{Rota}/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _anonimo.GetAsync($"{Rota}/{id}")).StatusCode);
    }
}
