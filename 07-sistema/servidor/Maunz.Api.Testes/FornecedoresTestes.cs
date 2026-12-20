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
public sealed class FornecedoresTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/fornecedores";
    private ApiFactory _api = null!;
    private HttpClient _estoque = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _estoque = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Eva", "eva@exemplo.com", "estoque"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private static FornecedorEntrada Novo(string nome, string? contato = null, string? telefone = null, string? email = null, string? observacao = null, int? prazo = null, string? pagamento = null) =>
        new(nome, contato, telefone, email, observacao, prazo, pagamento);

    private async Task<FornecedorResposta> CadastrarAsync(FornecedorEntrada entrada)
    {
        var resposta = await _estoque.PostAsJsonAsync(Rota, entrada);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<FornecedorResposta>())!;
    }

    private static async Task<Dictionary<string, string[]>> ErrosAsync(HttpResponseMessage resposta)
    {
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }

    // CA56
    [Fact]
    public async Task Estoque_cadastra_fornecedor_com_contato_e_condicoes_e_ele_aparece_na_lista()
    {
        var resposta = await _estoque.PostAsJsonAsync(Rota, Novo("Papelaria Sul", "Dona Rita", "11977770000", "vendas@sul.com", "Frete grátis", 5, "30 dias"));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = (await resposta.Content.ReadFromJsonAsync<FornecedorResposta>())!;
        Assert.Equal($"{Rota}/{criado.Id}", resposta.Headers.Location!.OriginalString);
        Assert.Equal(1, criado.Versao);
        Assert.Equal("Dona Rita", criado.Contato);
        Assert.Equal(5, criado.PrazoEntregaDias);
        Assert.Equal("30 dias", criado.CondicaoPagamento);
        var lista = await _estoque.GetFromJsonAsync<ListaPaginada<FornecedorResposta>>(Rota);
        Assert.Contains(lista!.Itens, f => f.Id == criado.Id);
        Assert.Equal(criado.Nome, (await _estoque.GetFromJsonAsync<FornecedorResposta>($"{Rota}/{criado.Id}"))!.Nome);
    }

    [Fact]
    public async Task Papeleiro_tambem_acessa()
    {
        var papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));

        Assert.Equal(HttpStatusCode.OK, (await papeleiro.GetAsync(Rota)).StatusCode);
    }

    // CA57
    [Fact]
    public async Task Nome_vazio_e_demais_campos_invalidos_devolvem_422_por_campo()
    {
        var vazio = await _estoque.PostAsJsonAsync(Rota, Novo("   "));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, vazio.StatusCode);
        Assert.Contains("nome", (await ErrosAsync(vazio)).Keys);

        var longo = await _estoque.PostAsJsonAsync(Rota, new FornecedorEntrada("Ok", new string('c', 121), new string('9', 21), "nao-e-email", null, -1, new string('p', 121)));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, longo.StatusCode);
        Assert.Equal(["condicaoPagamento", "contato", "email", "prazoEntregaDias", "telefone"], (await ErrosAsync(longo)).Keys.Order());
    }

    [Fact]
    public async Task Normaliza_vazio_para_nulo_e_aparas()
    {
        var criado = await CadastrarAsync(new FornecedorEntrada(" Sul ", "  ", "", " ", "   ", 0, "  "));

        Assert.Equal("Sul", criado.Nome);
        Assert.Null(criado.Contato);
        Assert.Null(criado.Telefone);
        Assert.Null(criado.Email);
        Assert.Null(criado.Observacao);
        Assert.Null(criado.CondicaoPagamento);
        Assert.Equal(0, criado.PrazoEntregaDias);
    }

    [Fact]
    public async Task Salvar_com_versao_antiga_devolve_409_e_nada_muda()
    {
        var sul = await CadastrarAsync(Novo("Sul"));
        var editada = await _estoque.PatchAsJsonAsync($"{Rota}/{sul.Id}", Novo("Sul Atacado") with { Versao = 1 });
        Assert.Equal(HttpStatusCode.OK, editada.StatusCode);
        Assert.Equal(2, (await editada.Content.ReadFromJsonAsync<FornecedorResposta>())!.Versao);

        var antiga = await _estoque.PatchAsJsonAsync($"{Rota}/{sul.Id}", Novo("Nome Perdido") with { Versao = 1 });

        Assert.Equal(HttpStatusCode.Conflict, antiga.StatusCode);
        Assert.Equal("application/problem+json", antiga.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Sul Atacado", (await _estoque.GetFromJsonAsync<FornecedorResposta>($"{Rota}/{sul.Id}"))!.Nome);
    }

    [Fact]
    public async Task Versao_vai_no_cabecalho_if_match_ou_no_corpo_e_sem_ela_devolve_422()
    {
        var sul = await CadastrarAsync(Novo("Sul"));

        var semVersao = await _estoque.PatchAsJsonAsync($"{Rota}/{sul.Id}", Novo("Sul B"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, semVersao.StatusCode);
        Assert.Contains("versao", (await ErrosAsync(semVersao)).Keys);

        var pedido = new HttpRequestMessage(HttpMethod.Patch, $"{Rota}/{sul.Id}") { Content = JsonContent.Create(Novo("Sul B")) };
        pedido.Headers.TryAddWithoutValidation("If-Match", "\"1\"");
        Assert.Equal(HttpStatusCode.OK, (await _estoque.SendAsync(pedido)).StatusCode);
    }

    [Fact]
    public async Task Editar_ou_obter_inexistente_devolve_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _estoque.PatchAsJsonAsync($"{Rota}/{Guid.NewGuid()}", Novo("Sul") with { Versao = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _estoque.GetAsync($"{Rota}/{Guid.NewGuid()}")).StatusCode);
    }

    // CA58
    [Fact]
    public async Task Excluir_fornecedor_ligado_a_insumo_e_logico_idempotente_e_o_vinculo_continua_legivel()
    {
        var sul = await CadastrarAsync(Novo("Sul"));
        var insumoId = await _api.NoBancoAsync(async b =>
        {
            var insumo = new Insumo("Fita", UnidadeMedida.M, 0.5m, 10m, null, DateTimeOffset.UtcNow);
            b.Add(insumo);
            b.Add(new InsumoFornecedor(insumo.Id, sul.Id, "F-1", 0.4m, true));
            await b.SaveChangesAsync();
            return insumo.Id;
        });

        Assert.Equal(HttpStatusCode.NoContent, (await _estoque.DeleteAsync($"{Rota}/{sul.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _estoque.DeleteAsync($"{Rota}/{sul.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _estoque.GetAsync($"{Rota}/{sul.Id}")).StatusCode);
        Assert.DoesNotContain((await _estoque.GetFromJsonAsync<ListaPaginada<FornecedorResposta>>(Rota))!.Itens, f => f.Id == sul.Id);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Fornecedores.IgnoreQueryFilters().CountAsync(f => f.Id == sul.Id && f.ExcluidoEm != null)));
        Assert.Equal(1, await _api.NoBancoAsync(b => b.InsumoFornecedores.CountAsync(v => v.InsumoId == insumoId && v.FornecedorId == sul.Id)));
    }

    [Fact]
    public async Task Papel_errado_recebe_403_e_sem_login_401_em_todas_as_rotas()
    {
        var comoCliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Cida", "cida@exemplo.com", "cliente"));
        var id = Guid.NewGuid();

        foreach (var cliente in new[] { comoCliente, _api.CreateClient() })
        {
            var esperado = cliente == comoCliente ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
            Assert.Equal(esperado, (await cliente.GetAsync(Rota)).StatusCode);
            Assert.Equal(esperado, (await cliente.PostAsJsonAsync(Rota, Novo("Sul"))).StatusCode);
            Assert.Equal(esperado, (await cliente.GetAsync($"{Rota}/{id}")).StatusCode);
            Assert.Equal(esperado, (await cliente.PatchAsJsonAsync($"{Rota}/{id}", Novo("Sul") with { Versao = 1 })).StatusCode);
            Assert.Equal(esperado, (await cliente.DeleteAsync($"{Rota}/{id}")).StatusCode);
        }
    }

    [Fact]
    public async Task Lista_pagina_busca_sem_diferenciar_maiusculas_e_ordena_por_nome()
    {
        await CadastrarAsync(Novo("Carla Papéis", "Carlos"));
        await CadastrarAsync(Novo("Ana Fitas", null, "3300001111"));
        await CadastrarAsync(Novo("Bia Tintas", null, null, "bia@tintas.com"));
        await CadastrarAsync(Novo("Davi 100%"));

        var pagina1 = await _estoque.GetFromJsonAsync<ListaPaginada<FornecedorResposta>>($"{Rota}?pagina=1&tamanho=2");
        var pagina2 = await _estoque.GetFromJsonAsync<ListaPaginada<FornecedorResposta>>($"{Rota}?pagina=2&tamanho=2");
        Assert.Equal(["Ana Fitas", "Bia Tintas"], pagina1!.Itens.Select(f => f.Nome));
        Assert.Equal(4, pagina1.Total);
        Assert.Equal(["Carla Papéis", "Davi 100%"], pagina2!.Itens.Select(f => f.Nome));

        Assert.Equal(["Ana Fitas"], (await Buscar("FITAS")).Itens.Select(f => f.Nome));
        Assert.Equal(["Carla Papéis"], (await Buscar("carlos")).Itens.Select(f => f.Nome));
        Assert.Equal(["Bia Tintas"], (await Buscar("BIA@TINTAS")).Itens.Select(f => f.Nome));
        Assert.Equal(["Ana Fitas"], (await Buscar("330000")).Itens.Select(f => f.Nome));
        Assert.Equal(["Davi 100%"], (await Buscar("%")).Itens.Select(f => f.Nome));
        Assert.Equal(100, (await _estoque.GetFromJsonAsync<ListaPaginada<FornecedorResposta>>($"{Rota}?tamanho=500"))!.Tamanho);
    }

    private async Task<ListaPaginada<FornecedorResposta>> Buscar(string q) =>
        (await _estoque.GetFromJsonAsync<ListaPaginada<FornecedorResposta>>($"{Rota}?q={Uri.EscapeDataString(q)}"))!;

    [Fact]
    public async Task Rastro_e_auditoria_gravam_so_ids_e_nomes_de_campos()
    {
        var sul = await CadastrarAsync(Novo("Sul Papéis", "Rita"));
        await _estoque.PatchAsJsonAsync($"{Rota}/{sul.Id}", Novo("Sul Papéis", "Rita", "11888880000") with { Versao = 1 });
        await _estoque.DeleteAsync($"{Rota}/{sul.Id}");

        var (fornecedor, auditorias, eva) = await _api.NoBancoAsync(async b => (
            await b.Fornecedores.IgnoreQueryFilters().SingleAsync(f => f.Id == sul.Id),
            await b.Auditorias.Where(a => a.RegistroId == sul.Id).OrderBy(a => a.CriadoEm).ThenBy(a => a.Id).ToListAsync(),
            await b.Usuarios.SingleAsync(u => u.Email == "eva@exemplo.com")));

        Assert.Equal(eva.Id, fornecedor.CriadoPor);
        Assert.Equal(eva.Id, fornecedor.AtualizadoPor);
        Assert.Equal([AcaoAuditoria.Criou, AcaoAuditoria.Alterou, AcaoAuditoria.Excluiu], auditorias.Select(a => a.Acao));
        Assert.All(auditorias, a => Assert.Equal(eva.Id, a.UsuarioId));
        Assert.All(auditorias, a => Assert.Equal("fornecedor", a.Tabela));
        Assert.Equal("""{"campos":["telefone"]}""", JsonSerializer.Serialize(JsonSerializer.Deserialize<JsonElement>(auditorias[1].Alteracoes!)));
        Assert.DoesNotContain(auditorias, a => a.Alteracoes?.Contains("Rita") == true);
    }
}
