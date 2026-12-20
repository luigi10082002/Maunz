using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

[Collection(BancoColecao.Nome)]
public sealed class ClientesTestes(BancoFixture banco) : IAsyncLifetime
{
    private const string Rota = "/api/v1/clientes";
    private ApiFactory _api = null!;
    private HttpClient _papeleiro = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync());
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private static ClienteEntrada Novo(string nome, string? email = null, string? telefone = "11999990000") => new(nome, email, telefone, null, null);

    private async Task<ClienteResposta> CadastrarAsync(ClienteEntrada entrada)
    {
        var resposta = await _papeleiro.PostAsJsonAsync(Rota, entrada);
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        return (await resposta.Content.ReadFromJsonAsync<ClienteResposta>())!;
    }

    private static async Task<Dictionary<string, string[]>> ErrosAsync(HttpResponseMessage resposta)
    {
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType?.MediaType);
        using var doc = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("errors").Deserialize<Dictionary<string, string[]>>()!;
    }

    // CA51
    [Fact]
    public async Task Cadastra_cliente_sem_conta_com_nome_e_telefone_e_ele_aparece_na_lista()
    {
        var resposta = await _papeleiro.PostAsJsonAsync(Rota, Novo("Ana Souza"));

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var criado = (await resposta.Content.ReadFromJsonAsync<ClienteResposta>())!;
        Assert.Equal($"{Rota}/{criado.Id}", resposta.Headers.Location!.OriginalString);
        Assert.Equal(1, criado.Versao);
        Assert.Null(await _api.NoBancoAsync(async b => (await b.Clientes.SingleAsync(c => c.Id == criado.Id)).UsuarioId));
        var lista = await _papeleiro.GetFromJsonAsync<ListaPaginada<ClienteResposta>>(Rota);
        Assert.Contains(lista!.Itens, c => c.Id == criado.Id);
    }

    // CA52
    [Fact]
    public async Task Sem_telefone_e_sem_email_devolve_422()
    {
        var resposta = await _papeleiro.PostAsJsonAsync(Rota, new ClienteEntrada("Ana", " ", "", null, null));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        var erros = await ErrosAsync(resposta);
        Assert.Contains("telefone", erros.Keys);
        Assert.Contains("email", erros.Keys);
    }

    [Fact]
    public async Task Email_repetido_entre_ativos_devolve_409_no_campo_email_e_pode_ser_reusado_apos_excluir()
    {
        var primeiro = await CadastrarAsync(Novo("Ana", "ana@exemplo.com"));

        var repetido = await _papeleiro.PostAsJsonAsync(Rota, Novo("Outra Ana", "ANA@exemplo.com"));

        Assert.Equal(HttpStatusCode.Conflict, repetido.StatusCode);
        Assert.Contains("email", (await ErrosAsync(repetido)).Keys);
        await _papeleiro.DeleteAsync($"{Rota}/{primeiro.Id}");
        Assert.Equal(HttpStatusCode.Created, (await _papeleiro.PostAsJsonAsync(Rota, Novo("Outra Ana", "ana@exemplo.com"))).StatusCode);
    }

    [Fact]
    public async Task Editar_para_email_de_outro_cliente_devolve_409()
    {
        await CadastrarAsync(Novo("Ana", "ana@exemplo.com"));
        var beto = await CadastrarAsync(Novo("Beto", "beto@exemplo.com"));

        var resposta = await _papeleiro.PatchAsJsonAsync($"{Rota}/{beto.Id}", Novo("Beto", "ana@exemplo.com") with { Versao = beto.Versao });

        Assert.Equal(HttpStatusCode.Conflict, resposta.StatusCode);
        Assert.Contains("email", (await ErrosAsync(resposta)).Keys);
    }

    // CA53
    [Fact]
    public async Task Salvar_com_versao_antiga_devolve_409_e_nada_muda()
    {
        var ana = await CadastrarAsync(Novo("Ana"));
        var editada = await _papeleiro.PatchAsJsonAsync($"{Rota}/{ana.Id}", Novo("Ana Maria") with { Versao = 1 });
        Assert.Equal(HttpStatusCode.OK, editada.StatusCode);
        Assert.Equal(2, (await editada.Content.ReadFromJsonAsync<ClienteResposta>())!.Versao);

        var antiga = await _papeleiro.PatchAsJsonAsync($"{Rota}/{ana.Id}", Novo("Nome Perdido") with { Versao = 1 });

        Assert.Equal(HttpStatusCode.Conflict, antiga.StatusCode);
        Assert.Equal("application/problem+json", antiga.Content.Headers.ContentType?.MediaType);
        var atual = await _papeleiro.GetFromJsonAsync<ClienteResposta>($"{Rota}/{ana.Id}");
        Assert.Equal("Ana Maria", atual!.Nome);
        Assert.Equal(2, atual.Versao);
    }

    [Fact]
    public async Task Versao_vai_no_cabecalho_if_match_ou_no_corpo_e_sem_ela_devolve_422()
    {
        var ana = await CadastrarAsync(Novo("Ana"));

        var semVersao = await _papeleiro.PatchAsJsonAsync($"{Rota}/{ana.Id}", Novo("Ana B"));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, semVersao.StatusCode);
        Assert.Contains("versao", (await ErrosAsync(semVersao)).Keys);

        var pedido = new HttpRequestMessage(HttpMethod.Patch, $"{Rota}/{ana.Id}") { Content = JsonContent.Create(Novo("Ana B")) };
        pedido.Headers.TryAddWithoutValidation("If-Match", "\"1\"");
        var comCabecalho = await _papeleiro.SendAsync(pedido);
        Assert.Equal(HttpStatusCode.OK, comCabecalho.StatusCode);
    }

    [Fact]
    public async Task Editar_cliente_inexistente_devolve_404()
    {
        var resposta = await _papeleiro.PatchAsJsonAsync($"{Rota}/{Guid.NewGuid()}", Novo("Ana") with { Versao = 1 });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    // CA54
    [Fact]
    public async Task Excluir_devolve_204_e_repetir_tambem_some_da_lista_e_o_get_devolve_404_mas_a_linha_fica()
    {
        var ana = await CadastrarAsync(Novo("Ana"));

        Assert.Equal(HttpStatusCode.NoContent, (await _papeleiro.DeleteAsync($"{Rota}/{ana.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _papeleiro.DeleteAsync($"{Rota}/{ana.Id}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _papeleiro.GetAsync($"{Rota}/{ana.Id}")).StatusCode);
        var lista = await _papeleiro.GetFromJsonAsync<ListaPaginada<ClienteResposta>>(Rota);
        Assert.DoesNotContain(lista!.Itens, c => c.Id == ana.Id);
        Assert.Equal(1, await _api.NoBancoAsync(b => b.Clientes.IgnoreQueryFilters().CountAsync(c => c.Id == ana.Id && c.ExcluidoEm != null)));
    }

    // CA55
    [Fact]
    public async Task Papel_cliente_recebe_403_e_sem_login_401_em_todas_as_rotas()
    {
        var comoCliente = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Cida", "cida@exemplo.com", "cliente"));
        var id = Guid.NewGuid();

        foreach (var cliente in new[] { comoCliente, _api.CreateClient() })
        {
            var esperado = cliente == comoCliente ? HttpStatusCode.Forbidden : HttpStatusCode.Unauthorized;
            Assert.Equal(esperado, (await cliente.GetAsync(Rota)).StatusCode);
            Assert.Equal(esperado, (await cliente.PostAsJsonAsync(Rota, Novo("Ana"))).StatusCode);
            Assert.Equal(esperado, (await cliente.GetAsync($"{Rota}/{id}")).StatusCode);
            Assert.Equal(esperado, (await cliente.PatchAsJsonAsync($"{Rota}/{id}", Novo("Ana") with { Versao = 1 })).StatusCode);
            Assert.Equal(esperado, (await cliente.DeleteAsync($"{Rota}/{id}")).StatusCode);
        }
    }

    [Fact]
    public async Task Valida_nome_email_e_cpf_com_422_por_campo()
    {
        var resposta = await _papeleiro.PostAsJsonAsync(Rota, new ClienteEntrada(null, "nao-e-email", "1199", "123", null));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        var erros = await ErrosAsync(resposta);
        Assert.Equal(["cpf", "email", "nome"], erros.Keys.Order());
    }

    [Fact]
    public async Task Normaliza_vazio_para_nulo_e_tira_a_pontuacao_do_cpf()
    {
        var criado = await CadastrarAsync(new ClienteEntrada(" Ana ", "  ", "11999990000", "123.456.789-09", "   "));

        Assert.Equal("Ana", criado.Nome);
        Assert.Null(criado.Email);
        Assert.Null(criado.Observacao);
        Assert.Equal("12345678909", criado.Cpf);
    }

    [Fact]
    public async Task Lista_pagina_busca_sem_diferenciar_maiusculas_e_ordena_por_nome()
    {
        foreach (var nome in new[] { "Carla", "Ana", "Bia", "Davi" }) await CadastrarAsync(Novo(nome, $"{nome.ToLower()}@loja.com", $"3300000{nome.Length}"));
        await CadastrarAsync(Novo("Eva 100%", null, "21988887777"));

        var pagina1 = await _papeleiro.GetFromJsonAsync<ListaPaginada<ClienteResposta>>($"{Rota}?pagina=1&tamanho=2");
        var pagina3 = await _papeleiro.GetFromJsonAsync<ListaPaginada<ClienteResposta>>($"{Rota}?pagina=3&tamanho=2");
        Assert.Equal(["Ana", "Bia"], pagina1!.Itens.Select(c => c.Nome));
        Assert.Equal(5, pagina1.Total);
        Assert.Equal(["Eva 100%"], pagina3!.Itens.Select(c => c.Nome));

        Assert.Equal(["Carla"], (await Buscar("CARL")).Itens.Select(c => c.Nome));
        Assert.Equal(["Davi"], (await Buscar("DAVI@LOJA")).Itens.Select(c => c.Nome));
        Assert.Equal(["Eva 100%"], (await Buscar("2198888")).Itens.Select(c => c.Nome));
        Assert.Equal(["Eva 100%"], (await Buscar("100%")).Itens.Select(c => c.Nome));
        Assert.Equal(["Eva 100%"], (await Buscar("%")).Itens.Select(c => c.Nome));
        Assert.Equal(100, (await _papeleiro.GetFromJsonAsync<ListaPaginada<ClienteResposta>>($"{Rota}?tamanho=500"))!.Tamanho);
    }

    private async Task<ListaPaginada<ClienteResposta>> Buscar(string q) =>
        (await _papeleiro.GetFromJsonAsync<ListaPaginada<ClienteResposta>>($"{Rota}?q={Uri.EscapeDataString(q)}"))!;

    [Fact]
    public async Task Rastro_e_auditoria_gravam_so_ids_e_nomes_de_campos()
    {
        var ana = await CadastrarAsync(Novo("Ana Souza", "ana@exemplo.com"));
        await _papeleiro.PatchAsJsonAsync($"{Rota}/{ana.Id}", Novo("Ana Souza", "ana@exemplo.com", "11888880000") with { Versao = 1 });
        await _papeleiro.DeleteAsync($"{Rota}/{ana.Id}");

        var (cliente, auditorias, beto) = await _api.NoBancoAsync(async b => (
            await b.Clientes.IgnoreQueryFilters().SingleAsync(c => c.Id == ana.Id),
            await b.Auditorias.Where(a => a.RegistroId == ana.Id).OrderBy(a => a.CriadoEm).ThenBy(a => a.Id).ToListAsync(),
            await b.Usuarios.SingleAsync(u => u.Email == "beto@exemplo.com")));

        Assert.Equal(beto.Id, cliente.CriadoPor);
        Assert.Equal(beto.Id, cliente.AtualizadoPor);
        Assert.True(cliente.AtualizadoEm >= cliente.CriadoEm);
        Assert.Equal([AcaoAuditoria.Criou, AcaoAuditoria.Alterou, AcaoAuditoria.Excluiu], auditorias.Select(a => a.Acao));
        Assert.All(auditorias, a => Assert.Equal(beto.Id, a.UsuarioId));
        Assert.All(auditorias, a => Assert.Equal("cliente", a.Tabela));
        Assert.Equal("""{"campos":["telefone"]}""", JsonSerializer.Serialize(JsonSerializer.Deserialize<JsonElement>(auditorias[1].Alteracoes!)));
        Assert.DoesNotContain(auditorias, a => a.Alteracoes?.Contains("Ana") == true || a.Alteracoes?.Contains("@") == true);
    }
}
