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
public sealed class InsumosTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/insumos";
    private ApiFactory _api = null!;
    private HttpClient _estoque = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _estoque = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Eva", "eva@exemplo.com", "estoque"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private static InsumoEntrada Novo(string nome, string unidade = "m", decimal custo = 0.5m, decimal minimo = 10m) => new(nome, unidade, custo, minimo);

    private async Task<InsumoResposta> CadastrarAsync(InsumoEntrada entrada)
    {
        var resposta = await _estoque.PostAsJsonAsync(Rota, entrada);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<InsumoResposta>())!;
    }

    private async Task<Guid> FornecedorAsync(string nome, bool excluido = false) =>
        await _api.NoBancoAsync(async b =>
        {
            var f = new Fornecedor(nome, null, null, null, null, null, null, null, DateTimeOffset.UtcNow);
            if (excluido) f.Excluir(null, DateTimeOffset.UtcNow);
            b.Add(f);
            await b.SaveChangesAsync();
            return f.Id;
        });

    private static InsumoFornecedorEntrada Vinculo(Guid fornecedor, bool principal = false, string? codigo = null, decimal? custo = null) => new(fornecedor, codigo, custo, principal);

    private async Task<int> VersaoAsync(Guid insumo) => (await _estoque.GetFromJsonAsync<InsumoResposta>($"{Rota}/{insumo}"))!.Versao;

    private async Task<HttpResponseMessage> Substituir(Guid insumo, params InsumoFornecedorEntrada[] lista) =>
        await _estoque.PutAsJsonAsync($"{Rota}/{insumo}/fornecedores", new InsumoFornecedoresEntrada([.. lista], await VersaoAsync(insumo)));

    private static async Task<Dictionary<string, string[]>> ErrosAsync(HttpResponseMessage resposta)
    {
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }

    [Fact]
    public async Task Estoque_cadastra_insumo_e_ele_aparece_na_lista_e_na_consulta()
    {
        var resposta = await _estoque.PostAsJsonAsync(Rota, Novo("Fita de cetim", "M", 0.25m, 5m));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = (await resposta.Content.ReadFromJsonAsync<InsumoResposta>())!;
        Assert.Equal($"{Rota}/{criado.Id}", resposta.Headers.Location!.OriginalString);
        Assert.Equal("m", criado.Unidade);
        Assert.Equal(1, criado.Versao);
        Assert.Empty(criado.Fornecedores);
        Assert.Contains((await _estoque.GetFromJsonAsync<ListaPaginada<InsumoResposta>>(Rota))!.Itens, i => i.Id == criado.Id);
        Assert.Equal("Fita de cetim", (await _estoque.GetFromJsonAsync<InsumoResposta>($"{Rota}/{criado.Id}"))!.Nome);
    }

    // CA59
    [Fact]
    public async Task Custo_com_quatro_casas_volta_igual()
    {
        var criado = await CadastrarAsync(Novo("Cola", "g", 0.1234m, 2.125m));

        var lido = (await _estoque.GetFromJsonAsync<InsumoResposta>($"{Rota}/{criado.Id}"))!;
        Assert.Equal(0.1234m, lido.CustoUnitario);
        Assert.Equal(2.125m, lido.EstoqueMinimo);
        Assert.Equal(0.1234m, await _api.NoBancoAsync(b => b.Insumos.Where(i => i.Id == criado.Id).Select(i => i.CustoUnitario).SingleAsync()));
    }

    [Fact]
    public async Task Custo_ou_estoque_negativo_e_unidade_fora_da_lista_devolvem_422_por_campo()
    {
        var negativos = await _estoque.PostAsJsonAsync(Rota, Novo("A", "m", -0.01m, -1m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, negativos.StatusCode);
        Assert.Equal(["custoUnitario", "estoqueMinimo"], (await ErrosAsync(negativos)).Keys.Order());

        foreach (var unidade in new[] { "litro", "1", "", "un,kg" })
        {
            var invalida = await _estoque.PostAsJsonAsync(Rota, Novo("B", unidade));
            Assert.Equal(HttpStatusCode.UnprocessableEntity, invalida.StatusCode);
            Assert.Contains("unidade", (await ErrosAsync(invalida)).Keys);
        }

        var vazio = await _estoque.PostAsJsonAsync(Rota, Novo("  "));
        Assert.Contains("nome", (await ErrosAsync(vazio)).Keys);
        var casas = await _estoque.PostAsJsonAsync(Rota, Novo("C", "m", 0.12345m));
        Assert.Contains("custoUnitario", (await ErrosAsync(casas)).Keys);
    }

    // CA62
    [Fact]
    public async Task Nome_repetido_entre_ativos_devolve_409_e_depois_de_excluir_o_antigo_aceita()
    {
        var antigo = await CadastrarAsync(Novo("Papel Kraft"));

        var repetido = await _estoque.PostAsJsonAsync(Rota, Novo("  papel kraft "));
        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Contains("nome", (await ErrosAsync(repetido)).Keys);

        var outro = await CadastrarAsync(Novo("Papel Pardo"));
        var renomear = await _estoque.PatchAsJsonAsync($"{Rota}/{outro.Id}", Novo("PAPEL KRAFT") with { Versao = 1 });
        Assert.Equal(HttpStatusCode.Conflict, renomear.StatusCode);
        Assert.Contains("nome", (await ErrosAsync(renomear)).Keys);

        Assert.Equal(HttpStatusCode.NoContent, (await _estoque.DeleteAsync($"{Rota}/{antigo.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await _estoque.PostAsJsonAsync(Rota, Novo("Papel Kraft"))).StatusCode);
    }

    [Fact]
    public async Task Edicao_com_versao_antiga_devolve_409_e_excluir_e_logico_e_idempotente()
    {
        var fita = await CadastrarAsync(Novo("Fita"));
        var editada = await _estoque.PatchAsJsonAsync($"{Rota}/{fita.Id}", Novo("Fita larga", "kg", 1m, 2m) with { Versao = 1 });
        Assert.Equal(HttpStatusCode.OK, editada.StatusCode);
        Assert.Equal(("kg", 2), ((await editada.Content.ReadFromJsonAsync<InsumoResposta>())!) is var r ? (r.Unidade, r.Versao) : default);

        Assert.Equal(HttpStatusCode.Conflict, (await _estoque.PatchAsJsonAsync($"{Rota}/{fita.Id}", Novo("Perdido") with { Versao = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _estoque.PatchAsJsonAsync($"{Rota}/{fita.Id}", Novo("Sem versao"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _estoque.PatchAsJsonAsync($"{Rota}/{Guid.NewGuid()}", Novo("X") with { Versao = 1 })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _estoque.DeleteAsync($"{Rota}/{fita.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _estoque.DeleteAsync($"{Rota}/{fita.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _estoque.GetAsync($"{Rota}/{fita.Id}")).StatusCode);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Insumos.IgnoreQueryFilters().CountAsync(i => i.Id == fita.Id && i.ExcluidoEm != null)));
    }

    // CA60
    [Fact]
    public async Task Lista_com_dois_principais_ou_sem_principal_devolve_422_e_com_um_principal_aceita()
    {
        var insumo = await CadastrarAsync(Novo("Fita"));
        var a = await FornecedorAsync("A");
        var b = await FornecedorAsync("B");

        var dois = await Substituir(insumo.Id, Vinculo(a, true), Vinculo(b, true));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, dois.StatusCode);
        Assert.Contains("fornecedores", (await ErrosAsync(dois)).Keys);
        var nenhum = await Substituir(insumo.Id, Vinculo(a), Vinculo(b));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, nenhum.StatusCode);
        var repetido = await Substituir(insumo.Id, Vinculo(a, true), Vinculo(a));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, repetido.StatusCode);
        var negativo = await Substituir(insumo.Id, Vinculo(a, true, custo: -1m));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, negativo.StatusCode);
        Assert.Empty((await _estoque.GetFromJsonAsync<InsumoResposta>($"{Rota}/{insumo.Id}"))!.Fornecedores);

        var um = await Substituir(insumo.Id, Vinculo(a, true, "A-1", 0.3m), Vinculo(b));
        Assert.Equal(HttpStatusCode.OK, um.StatusCode);
        var lido = (await _estoque.GetFromJsonAsync<InsumoResposta>($"{Rota}/{insumo.Id}"))!;
        Assert.Equal(["A", "B"], lido.Fornecedores.Select(f => f.Nome));
        Assert.Equal([true, false], lido.Fornecedores.Select(f => f.Preferido));
        Assert.Equal("A-1", lido.Fornecedores[0].CodigoFornecedor);
        Assert.Equal(0.3m, lido.Fornecedores[0].UltimoCusto);
    }

    [Fact]
    public async Task Lista_vazia_remove_todos_e_a_lista_do_insumo_aparece_na_listagem()
    {
        var insumo = await CadastrarAsync(Novo("Fita"));
        var a = await FornecedorAsync("A");
        await Substituir(insumo.Id, Vinculo(a, true));
        Assert.Single((await _estoque.GetFromJsonAsync<ListaPaginada<InsumoResposta>>(Rota))!.Itens.Single().Fornecedores);

        var vazia = await Substituir(insumo.Id);

        Assert.Equal(HttpStatusCode.OK, vazia.StatusCode);
        Assert.Empty((await vazia.Content.ReadFromJsonAsync<InsumoResposta>())!.Fornecedores);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.InsumoFornecedores.CountAsync()));
        var semCorpo = await _estoque.PutAsJsonAsync($"{Rota}/{insumo.Id}/fornecedores", new InsumoFornecedoresEntrada(null, await VersaoAsync(insumo.Id)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, semCorpo.StatusCode);
    }

    // CA61
    [Fact]
    public async Task Fornecedor_excluido_ou_inexistente_na_lista_devolve_422_e_nada_muda()
    {
        var insumo = await CadastrarAsync(Novo("Fita"));
        var bom = await FornecedorAsync("Bom");
        var excluido = await FornecedorAsync("Velho", excluido: true);
        await Substituir(insumo.Id, Vinculo(bom, true));

        var comExcluido = await Substituir(insumo.Id, Vinculo(bom, true), Vinculo(excluido));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, comExcluido.StatusCode);
        Assert.Contains("fornecedores[1].fornecedorId", (await ErrosAsync(comExcluido)).Keys);
        var inexistente = await Substituir(insumo.Id, Vinculo(Guid.NewGuid(), true));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, inexistente.StatusCode);

        Assert.Equal(["Bom"], (await _estoque.GetFromJsonAsync<InsumoResposta>($"{Rota}/{insumo.Id}"))!.Fornecedores.Select(f => f.Nome));
        Assert.Equal(HttpStatusCode.NotFound, (await _estoque.PutAsJsonAsync($"{Rota}/{Guid.NewGuid()}/fornecedores", new InsumoFornecedoresEntrada([Vinculo(bom, true)], 1))).StatusCode);
    }

    // CA63
    [Fact]
    public async Task Repetir_o_mesmo_put_da_o_mesmo_resultado_sem_mexer_na_versao()
    {
        var insumo = await CadastrarAsync(Novo("Fita"));
        var a = await FornecedorAsync("A");
        var b = await FornecedorAsync("B");

        var primeira = (await (await Substituir(insumo.Id, Vinculo(a, true, "A-1"), Vinculo(b))).Content.ReadFromJsonAsync<InsumoResposta>())!;
        var segunda = (await (await Substituir(insumo.Id, Vinculo(b), Vinculo(a, true, "A-1"))).Content.ReadFromJsonAsync<InsumoResposta>())!;

        Assert.Equal(2, primeira.Versao);
        Assert.Equal(primeira.Versao, segunda.Versao);
        Assert.Equal(primeira.Fornecedores, segunda.Fornecedores);
        Assert.Equal(2, await _api.NoBancoAsync(x => x.InsumoFornecedores.CountAsync()));
    }

    [Fact]
    public async Task Put_de_fornecedores_exige_a_versao_atual()
    {
        var insumo = await CadastrarAsync(Novo("Fita"));
        var a = await FornecedorAsync("A");
        var url = $"{Rota}/{insumo.Id}/fornecedores";

        var sem = await _estoque.PutAsJsonAsync(url, new InsumoFornecedoresEntrada([Vinculo(a, true)]));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, sem.StatusCode);
        Assert.Contains("versao", (await ErrosAsync(sem)).Keys);

        var antiga = await _estoque.PutAsJsonAsync(url, new InsumoFornecedoresEntrada([Vinculo(a, true)], insumo.Versao + 5));
        Assert.Equal(HttpStatusCode.Conflict, antiga.StatusCode);
        Assert.Empty((await _estoque.GetFromJsonAsync<InsumoResposta>($"{Rota}/{insumo.Id}"))!.Fornecedores);

        var pedido = new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(new InsumoFornecedoresEntrada([Vinculo(a, true)])) };
        pedido.Headers.TryAddWithoutValidation("If-Match", $"\"{insumo.Versao}\"");
        var pelaCabecalho = await _estoque.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.OK, pelaCabecalho.StatusCode);

        var velha = await _estoque.PutAsJsonAsync(url, new InsumoFornecedoresEntrada([], insumo.Versao));
        Assert.Equal(HttpStatusCode.Conflict, velha.StatusCode);
        Assert.Single((await _estoque.GetFromJsonAsync<InsumoResposta>($"{Rota}/{insumo.Id}"))!.Fornecedores);
    }

    [Fact]
    public async Task Fornecedor_excluido_continua_legivel_no_insumo()
    {
        var insumo = await CadastrarAsync(Novo("Fita"));
        var a = await FornecedorAsync("A");
        await Substituir(insumo.Id, Vinculo(a, true));
        await _estoque.DeleteAsync($"/api/v1/fornecedores/{a}");

        Assert.Equal(["A"], (await _estoque.GetFromJsonAsync<InsumoResposta>($"{Rota}/{insumo.Id}"))!.Fornecedores.Select(f => f.Nome));
    }

    [Fact]
    public async Task Papel_errado_recebe_403_e_sem_login_401_em_todas_as_rotas()
    {
        var comoCliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Cida", "cida@exemplo.com", "cliente"));
        var papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        Assert.Equal(HttpStatusCode.OK, (await papeleiro.GetAsync(Rota)).StatusCode);
        var id = Guid.NewGuid();

        foreach (var cliente in new[] { comoCliente, _api.CreateClient() })
        {
            var esperado = cliente == comoCliente ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
            Assert.Equal(esperado, (await cliente.GetAsync(Rota)).StatusCode);
            Assert.Equal(esperado, (await cliente.PostAsJsonAsync(Rota, Novo("X"))).StatusCode);
            Assert.Equal(esperado, (await cliente.GetAsync($"{Rota}/{id}")).StatusCode);
            Assert.Equal(esperado, (await cliente.PatchAsJsonAsync($"{Rota}/{id}", Novo("X") with { Versao = 1 })).StatusCode);
            Assert.Equal(esperado, (await cliente.DeleteAsync($"{Rota}/{id}")).StatusCode);
            Assert.Equal(esperado, (await cliente.PutAsJsonAsync($"{Rota}/{id}/fornecedores", new InsumoFornecedoresEntrada([]))).StatusCode);
        }
    }

    [Fact]
    public async Task Lista_pagina_busca_e_ordena_por_nome()
    {
        foreach (var nome in new[] { "Cola 100%", "Anel", "Bobina", "Dobradiça" }) await CadastrarAsync(Novo(nome));

        var pagina = await _estoque.GetFromJsonAsync<ListaPaginada<InsumoResposta>>($"{Rota}?pagina=2&tamanho=2");
        Assert.Equal(["Cola 100%", "Dobradiça"], pagina!.Itens.Select(i => i.Nome));
        Assert.Equal(4, pagina.Total);
        Assert.Equal(["Bobina"], (await _estoque.GetFromJsonAsync<ListaPaginada<InsumoResposta>>($"{Rota}?q=BOB"))!.Itens.Select(i => i.Nome));
        Assert.Equal(["Cola 100%"], (await _estoque.GetFromJsonAsync<ListaPaginada<InsumoResposta>>($"{Rota}?q=%25"))!.Itens.Select(i => i.Nome));
    }

    [Fact]
    public async Task Auditoria_do_put_e_alterou_com_so_nomes_de_campos()
    {
        var insumo = await CadastrarAsync(Novo("Fita"));
        var a = await FornecedorAsync("Segredo Ltda");
        await Substituir(insumo.Id, Vinculo(a, true, "COD-SECRETO"));

        var auditorias = await _api.NoBancoAsync(b => b.Auditorias.Where(x => x.RegistroId == insumo.Id).OrderBy(x => x.CriadoEm).ThenBy(x => x.Id).ToListAsync());

        Assert.Equal([AcaoAuditoria.Criou, AcaoAuditoria.Alterou], auditorias.Select(x => x.Acao));
        Assert.All(auditorias, x => Assert.Equal("insumo", x.Tabela));
        Assert.Contains("\"fornecedores\"", auditorias[1].Alteracoes);
        Assert.DoesNotContain(auditorias, x => x.Alteracoes?.Contains("Segredo") == true || x.Alteracoes?.Contains("COD") == true);
    }
}
