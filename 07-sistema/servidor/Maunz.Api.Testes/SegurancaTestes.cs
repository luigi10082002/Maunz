using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Privacidade.Entrega;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>Revisão de segurança e auditoria (S6 P4: CA11, CA116, CA117).</summary>
[Collection(BancoColecao.Nome)]
public sealed class SegurancaTestes(BancoFixture banco)
{
    private static HttpClient Pessoa(ApiFactory api, params string[] papeis) =>
        api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Pessoa", $"{Guid.NewGuid():N}@exemplo.com", papeis));

    private static HttpClient Cliente(ApiFactory api, string nome) =>
        api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), nome, $"{nome.ToLowerInvariant()}@exemplo.com"));

    // ---- CA11 ----

    private static readonly string[] Papeis = ["cliente", "papeleiro", "estoque", "financeiro", "admin"];

    private const string C = "cliente", P = "papeleiro", E = "estoque", F = "financeiro", A = "admin";

    /// <summary>Abertas sem token, de propósito: o catálogo e o tema que o site mostra antes do login.</summary>
    private static readonly string[] Publicas = ["GET /api/v1/modelos", "GET /api/v1/modelos/{id}", "GET /api/v1/papelaria/fotos", "GET /api/v1/papelaria/privacidade", "GET /api/v1/tema", "GET /api/v1/tema/logo"];

    /// <summary>Quem entra em cada rota (método e caminho do OpenAPI, exatos). Rota nova sem linha aqui derruba o teste.</summary>
    private static readonly Dictionary<string, string[]> Acessos = new()
    {
        ["POST /api/v1/arquivos"] = [C, P],
        ["GET /api/v1/arquivos/{id}/impressao"] = [P],
        ["GET /api/v1/arquivos/{id}/link"] = [C, P],
        ["GET /api/v1/auditoria"] = [A],
        ["GET /api/v1/clientes"] = [P],
        ["POST /api/v1/clientes"] = [P],
        ["DELETE /api/v1/clientes/{id}"] = [P],
        ["GET /api/v1/clientes/{id}"] = [P],
        ["PATCH /api/v1/clientes/{id}"] = [P],
        ["POST /api/v1/clientes/{id}/anonimizacao"] = [P],
        ["POST /api/v1/clientes/{id}/copia"] = [P],
        ["GET /api/v1/categorias-despesa"] = [P, F],
        ["POST /api/v1/categorias-despesa"] = [P, F],
        ["PATCH /api/v1/categorias-despesa/{id}"] = [P, F],
        ["GET /api/v1/contas-pagar"] = [P, F],
        ["POST /api/v1/contas-pagar"] = [P, F],
        ["PATCH /api/v1/contas-pagar/{id}"] = [P, F],
        ["POST /api/v1/contas-pagar/{id}/cancelamento"] = [P, F],
        ["POST /api/v1/contas-pagar/{id}/pagamentos"] = [P, F],
        ["POST /api/v1/pagamentos/{id}/estorno"] = [P, F],
        ["POST /api/v1/caixa/lancamentos"] = [P, F],
        ["GET /api/v1/caixa"] = [P, F],
        ["GET /api/v1/caixa/fluxo"] = [P, F],
        ["GET /api/v1/cobrancas"] = [P, F],
        ["POST /api/v1/cobrancas/{id}/recebimentos"] = [P, F],
        ["GET /api/v1/eu"] = Papeis,
        ["GET /api/v1/eu/dados"] = [C],
        ["POST /api/v1/eu/dados"] = [C],
        ["GET /api/v1/eu/dados/{id}"] = [C],
        ["GET /api/v1/eu/dados/{id}/copia"] = [C],
        ["POST /api/v1/fichas/{id}/vigencia"] = [P],
        ["GET /api/v1/fontes"] = [P],
        ["GET /api/v1/formas-pagamento"] = [P, F],
        ["GET /api/v1/formas-pagamento/aceitas"] = [C, P],
        ["PATCH /api/v1/formas-pagamento/{forma}"] = [P, F],
        ["GET /api/v1/fornecedores"] = [P, E],
        ["POST /api/v1/fornecedores"] = [P, E],
        ["DELETE /api/v1/fornecedores/{id}"] = [P, E],
        ["GET /api/v1/fornecedores/{id}"] = [P, E],
        ["PATCH /api/v1/fornecedores/{id}"] = [P, E],
        ["GET /api/v1/insumos"] = [P, E],
        ["POST /api/v1/insumos"] = [P, E],
        ["DELETE /api/v1/insumos/{id}"] = [P, E],
        ["GET /api/v1/insumos/{id}"] = [P, E],
        ["PATCH /api/v1/insumos/{id}"] = [P, E],
        ["PUT /api/v1/insumos/{id}/fornecedores"] = [P, E],
        ["GET /api/v1/estoque"] = [P, E],
        ["GET /api/v1/estoque/{insumoId}/movimentos"] = [P, E],
        ["POST /api/v1/estoque/{insumoId}/movimentos"] = [P, E],
        ["POST /api/v1/estoque/movimentos/{id}/estorno"] = [P, E],
        ["POST /api/v1/estoque/inventarios"] = [P, E],
        ["GET /api/v1/estoque/inventarios/{id}"] = [P, E],
        ["GET /api/v1/producao"] = [P],
        ["PATCH /api/v1/pedidos/{id}/prioridade"] = [P],
        ["PATCH /api/v1/pedidos/{id}/entrega-prevista"] = [P],
        ["GET /api/v1/compras/necessidades"] = [P, E],
        ["GET /api/v1/compras"] = [P, E],
        ["POST /api/v1/compras"] = [P, E],
        ["DELETE /api/v1/compras/{id}"] = [P, E],
        ["GET /api/v1/compras/{id}"] = [P, E],
        ["PUT /api/v1/compras/{id}"] = [P, E],
        ["POST /api/v1/compras/{id}/cancelamento"] = [P, E],
        ["POST /api/v1/compras/{id}/envio"] = [P, E],
        ["POST /api/v1/compras/{id}/recebimentos"] = [P, E],
        ["POST /api/v1/modelos"] = [P],
        ["DELETE /api/v1/modelos/{id}"] = [P],
        ["PATCH /api/v1/modelos/{id}"] = [P],
        ["GET /api/v1/modelos/{id}/fichas"] = [P],
        ["POST /api/v1/modelos/{id}/fichas"] = [P],
        ["PUT /api/v1/modelos/{id}/incompatibilidades"] = [P],
        ["PUT /api/v1/modelos/{id}/partes"] = [P],
        ["GET /api/v1/papeis"] = [P],
        ["POST /api/v1/papeis"] = [P],
        ["GET /api/v1/papeis/{id}"] = [P],
        ["PATCH /api/v1/papeis/{id}"] = [P],
        ["GET /api/v1/painel"] = [P, E, F],
        ["GET /api/v1/papelaria"] = [P],
        ["PATCH /api/v1/papelaria"] = [P],
        ["GET /api/v1/pedidos"] = [C, P],
        ["POST /api/v1/pedidos"] = [C, P],
        ["GET /api/v1/pedidos-de-dados"] = [P],
        ["POST /api/v1/pedidos-de-dados/{id}/recusa"] = [P],
        ["DELETE /api/v1/pedidos/{id}"] = [C, P],
        ["GET /api/v1/pedidos/{id}"] = [C, P],
        ["POST /api/v1/pedidos/{id}/aceite"] = [P],
        ["POST /api/v1/pedidos/{id}/cancelamento"] = [C, P],
        ["GET /api/v1/pedidos/{id}/cobrancas"] = [C, P, F],
        ["GET /api/v1/pedidos/{id}/comentarios"] = [C, P],
        ["POST /api/v1/pedidos/{id}/comentarios"] = [C, P],
        ["POST /api/v1/pedidos/{id}/devolucao"] = [P],
        ["POST /api/v1/pedidos/{id}/devolucoes"] = [P, F],
        ["POST /api/v1/pedidos/{id}/envio"] = [C, P],
        ["POST /api/v1/pedidos/{id}/ficha"] = [P],
        ["PUT /api/v1/pedidos/{id}/itens"] = [C, P],
        ["GET /api/v1/pedidos/{id}/resumo"] = [C, P],
        ["POST /api/v1/pedidos/{id}/situacao"] = [P],
        ["GET /api/v1/pedidos/{id}/solicitacoes"] = [C, P],
        ["POST /api/v1/pedidos/{id}/solicitacoes"] = [C, P],
        ["GET /api/v1/pedidos/{id}/termos"] = [C, P],
        ["POST /api/v1/pedidos/{id}/termos/aceite"] = [C, P],
        ["POST /api/v1/recebimentos/{id}/estorno"] = [P, F],
        ["GET /api/v1/relatorios/consumo"] = [P, E],
        ["GET /api/v1/relatorios/pedidos"] = [P],
        ["GET /api/v1/relatorios/vendas"] = [P, F],
        ["DELETE /api/v1/solicitacoes/{id}"] = [C, P],
        ["POST /api/v1/solicitacoes/{id}/confirmacao"] = [C, P],
        ["POST /api/v1/solicitacoes/{id}/resposta"] = [P],
        ["PUT /api/v1/tema"] = [P],
        ["DELETE /api/v1/tema"] = [P],
        ["GET /api/v1/usuarios"] = [A],
    };

    private sealed record Rota(string Metodo, string Caminho, string? Corpo);

    private static async Task<List<Rota>> RotasDoOpenApiAsync(ApiFactory api)
    {
        using var doc = JsonDocument.Parse(await api.CreateClient().GetStringAsync("/openapi/v1.json"));
        return [.. from caminho in doc.RootElement.GetProperty("paths").EnumerateObject()
                   where caminho.Name.StartsWith("/api/") // fora dele só a rota de teste
                   from operacao in caminho.Value.EnumerateObject()
                   select new Rota(operacao.Name.ToUpperInvariant(), caminho.Name.TrimEnd('/'),
                       operacao.Value.TryGetProperty("requestBody", out var corpo)
                           ? corpo.GetProperty("content").EnumerateObject().First().Name : null)];
    }

    private static Task<HttpResponseMessage> ChamarAsync(HttpClient quem, Rota rota, Guid id)
    {
        var url = System.Text.RegularExpressions.Regex.Replace(rota.Caminho, @"\{[^}]+\}", m => m.Value == "{forma}" ? "pix" : id.ToString());
        var pedido = new HttpRequestMessage(new HttpMethod(rota.Metodo), url);
        // O tipo certo do corpo: com o errado o roteamento responde 415 antes de olhar o acesso.
        if (rota.Corpo is { } tipo)
            pedido.Content = tipo.StartsWith("multipart")
                ? new MultipartFormDataContent { { new StringContent("foto"), "tipo" } }
                : new StringContent("{}", Encoding.UTF8, "application/json");
        return quem.SendAsync(pedido);
    }

    [Fact]
    public async Task matriz_de_acesso()
    {
        await using var api = new ApiFactory(await banco.CriarBancoAsync());
        var cenario = await SemearAsync(api);
        var rotas = await RotasDoOpenApiAsync(api);
        Assert.True(rotas.Count > 50);
        var anonimo = api.CreateClient();
        var semPapel = Pessoa(api);
        var porPapel = Papeis.ToDictionary(p => p, p => Pessoa(api, p));
        var falhas = new List<string>();

        foreach (var rota in rotas)
        {
            var nome = $"{rota.Metodo} {rota.Caminho}";
            var sem = (await ChamarAsync(anonimo, rota, Guid.NewGuid())).StatusCode;
            if (Publicas.Contains(nome))
            {
                if (sem == HttpStatusCode.Unauthorized) falhas.Add($"{nome}: deveria ser pública");
                continue;
            }
            if (sem != HttpStatusCode.Unauthorized) falhas.Add($"{nome}: sem token {(int)sem}");
            if (!Acessos.TryGetValue(nome, out var entra)) { falhas.Add($"{nome}: sem linha na matriz"); continue; }
            var recusados = porPapel.Where(x => !entra.Contains(x.Key)).ToList();
            if (entra != Papeis) recusados.Add(new("nenhum", semPapel));
            foreach (var (papel, quem) in recusados)
            {
                var status = (await ChamarAsync(quem, rota, Guid.NewGuid())).StatusCode;
                if (status != HttpStatusCode.Forbidden) falhas.Add($"{nome}: papel {papel} {(int)status}");
            }
        }

        falhas.AddRange(Acessos.Keys.Except(rotas.Select(r => $"{r.Metodo} {r.Caminho}")).Select(n => $"{n}: linha sem rota"));

        // Recurso de outro: o que é da Ana não existe para a Bia.
        var ana = Cliente(api, "Ana");
        var bia = Cliente(api, "Bia");
        Assert.Equal(HttpStatusCode.OK, (await bia.GetAsync("/api/v1/eu")).StatusCode);
        var pedido = await LerAsync<PedidoResposta>(await ana.PostAsJsonAsync("/api/v1/pedidos",
            new PedidoEntrada(Itens: [new(cenario.Modelo, 1, [cenario.Azul], new("texto"))])), HttpStatusCode.Created);
        var dados = await LerAsync<PedidoDeDadosResposta>(await ana.PostAsJsonAsync("/api/v1/eu/dados", new PedidoDeDadosEntrada("copia")),
            HttpStatusCode.Created);
        var (solicitacao, arquivo) = await api.NoBancoAsync(async b =>
        {
            var usuario = await b.Usuarios.Where(u => u.Email == "ana@exemplo.com").Select(u => u.Id).SingleAsync();
            var versao = await b.Pedidos.Where(p => p.Id == pedido.Id).Select(p => p.VersaoVigenteId!.Value).SingleAsync();
            var s = new Solicitacao(pedido.Id, versao, TipoSolicitacao.Alteracao, "Trocar a cor", DateTimeOffset.UtcNow);
            var a = new Arquivo(usuario, TipoArquivo.Foto, "fotos/x.jpg", "image/jpeg", 1, 1, 1, DateTimeOffset.UtcNow);
            b.AddRange(s, a);
            await b.SaveChangesAsync();
            return (s.Id, a.Id);
        });
        var conferidas = 0;
        foreach (var rota in rotas.Where(r => r.Caminho.Contains("{id}") && Acessos.TryGetValue($"{r.Metodo} {r.Caminho}", out var q) && q.Contains(C)))
        {
            var id = rota.Caminho.Split('/')[3] switch { "pedidos" => pedido.Id, "solicitacoes" => solicitacao, "arquivos" => arquivo, _ => dados.Id };
            var status = (await ChamarAsync(bia, rota, id)).StatusCode;
            if (status != HttpStatusCode.NotFound) falhas.Add($"{rota.Metodo} {rota.Caminho}: recurso de outro {(int)status}");
            conferidas++;
        }

        Assert.True(falhas.Count == 0, string.Join('\n', falhas));
        Assert.True(conferidas >= 10, $"só {conferidas} rotas de outro dono");
    }

    // ---- CA116 ----

    private async Task<ApiFactory> ApertadaAsync(string limite) => new(await banco.CriarBancoAsync(), extra: new()
    {
        [$"Limites:{limite}:Permitidos"] = "2",
        [$"Limites:{limite}:JanelaSegundos"] = "600",
    });

    private static async Task ConferirLimiteAsync(Func<Task<HttpResponseMessage>> chamar)
    {
        for (var i = 0; i < 2; i++) Assert.NotEqual(HttpStatusCode.TooManyRequests, (await chamar()).StatusCode);
        var recusada = await chamar();
        Assert.Equal(HttpStatusCode.TooManyRequests, recusada.StatusCode);
        Assert.InRange(recusada.Headers.RetryAfter!.Delta!.Value.TotalSeconds, 1, 600);
        Assert.Equal("application/problem+json", recusada.Content.Headers.ContentType!.MediaType);
    }

    private static Task<HttpResponseMessage> EnviarNadaAsync(HttpClient quem) =>
        quem.PostAsync("/api/v1/arquivos", new MultipartFormDataContent { { new StringContent("foto"), "tipo" } });

    [Fact]
    public async Task limite_upload()
    {
        await using var api = await ApertadaAsync("Arquivos");
        var ana = Cliente(api, "Ana");

        await ConferirLimiteAsync(() => EnviarNadaAsync(ana));

        // A conta é por pessoa.
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await EnviarNadaAsync(Cliente(api, "Bia"))).StatusCode);
    }

    [Fact]
    public async Task limite_na_criacao_de_pedidos()
    {
        await using var api = await ApertadaAsync("Pedidos");
        var ana = Cliente(api, "Ana");

        await ConferirLimiteAsync(() => ana.PostAsJsonAsync("/api/v1/pedidos", new PedidoEntrada()));

        Assert.Equal(HttpStatusCode.OK, (await ana.GetAsync("/api/v1/pedidos")).StatusCode);
    }

    [Fact]
    public async Task limite_em_eu_dados()
    {
        await using var api = await ApertadaAsync("Dados");
        var ana = Cliente(api, "Ana");

        await ConferirLimiteAsync(() => ana.PostAsJsonAsync("/api/v1/eu/dados", new PedidoDeDadosEntrada("copia")));
    }

    [Fact]
    public async Task limite_na_copia_pela_papelaria()
    {
        await using var api = await ApertadaAsync("Copias");
        var papeleiro = Pessoa(api, "papeleiro");

        await ConferirLimiteAsync(() => papeleiro.PostAsync($"/api/v1/clientes/{Guid.NewGuid()}/copia", null));
    }

    [Fact]
    public async Task limite_no_download_da_copia()
    {
        await using var api = await ApertadaAsync("Copias");
        var ana = Cliente(api, "Ana");
        var dados = await LerAsync<PedidoDeDadosResposta>(await ana.PostAsJsonAsync("/api/v1/eu/dados", new PedidoDeDadosEntrada("copia")),
            HttpStatusCode.Created);

        await ConferirLimiteAsync(() => ana.GetAsync($"/api/v1/eu/dados/{dados.Id}/copia"));
    }

    private static Dictionary<string, string?> Producao(string audiencia = "maunz-api", string https = "true",
        string authority = "https://login.teste/realms/maunz") => new()
    {
        ["Autenticacao:Authority"] = authority,
        ["Autenticacao:Audiencia"] = audiencia,
        ["Autenticacao:ExigirHttps"] = https,
        ["Armazenamento:Endereco"] = "http://localhost:1",
        ["Armazenamento:Bucket"] = "maunz",
        ["Armazenamento:Usuario"] = "x",
        ["Armazenamento:Senha"] = "x",
    };

    [Fact]
    public async Task cabecalhos_presentes()
    {
        await using var api = new ApiFactory(await banco.CriarBancoAsync(), extra: Producao());
        await using var producao = api.WithWebHostBuilder(b => b.UseEnvironment("Production"));
        var cliente = producao.CreateClient();

        foreach (var url in new[] { "/saude", "/api/v1/eu", "/nao-existe" }) // 200, 401 e erro
        {
            var cabecalhos = (await cliente.GetAsync(url)).Headers;
            string Valor(string nome) => string.Join(",", cabecalhos.GetValues(nome));
            Assert.Equal("max-age=31536000", Valor("Strict-Transport-Security"));
            Assert.Equal("nosniff", Valor("X-Content-Type-Options"));
            Assert.Equal("DENY", Valor("X-Frame-Options"));
            Assert.Equal("no-referrer", Valor("Referrer-Policy"));
            Assert.Contains("frame-ancestors 'none'", Valor("Content-Security-Policy"));
        }
    }

    [Theory]
    [InlineData("", "true", "https://login.teste", "Audiencia")]
    [InlineData("maunz-api", "false", "https://login.teste", "ExigirHttps")]
    [InlineData("maunz-api", "true", "http://login.teste", "Authority")]
    [InlineData("maunz-api", "true", "", "Authority")]
    public async Task producao_nao_sobe_sem_https_e_audiencia(string audiencia, string https, string authority, string falta)
    {
        await using var api = new ApiFactory(await banco.CriarBancoAsync(), extra: Producao(audiencia, https, authority));
        await using var producao = api.WithWebHostBuilder(b => b.UseEnvironment("Production"));

        var erro = Assert.ThrowsAny<Exception>(() => producao.CreateClient());

        Assert.Contains(falta, erro.ToString());
    }

    // ---- CA117 ----

    private sealed class Parado(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    private static async Task<T> ObterAsync<T>(HttpClient quem, string url) => await LerAsync<T>(await quem.GetAsync(url), HttpStatusCode.OK);

    [Fact]
    public async Task auditoria_filtra()
    {
        // 01:30 UTC do dia 11 ainda é dia 10 na papelaria (São Paulo).
        await using var api = new ApiFactory(await banco.CriarBancoAsync(), new Parado(new(2026, 3, 11, 1, 30, 0, TimeSpan.Zero)));
        var papeleiro = Pessoa(api, "papeleiro");
        var admin = Pessoa(api, "admin");
        var ids = new List<Guid>();
        foreach (var nome in new[] { "Carla", "Duda" })
            ids.Add((await LerAsync<ClienteResposta>(await papeleiro.PostAsJsonAsync("/api/v1/clientes",
                new ClienteEntrada(nome, null, "11 98888-0000", null, null)), HttpStatusCode.Created)).Id);

        async Task<ListaPaginada<AuditoriaResposta>> Listar(string filtro) =>
            await ObterAsync<ListaPaginada<AuditoriaResposta>>(admin, "/api/v1/auditoria?" + filtro);

        var daCarla = Assert.Single((await Listar($"tabela=cliente&registroId={ids[0]}")).Itens);
        Assert.Equal(("cliente", ids[0], "criou"), (daCarla.Tabela, daCarla.RegistroId, daCarla.Acao));

        var pagina = await Listar("tabela=cliente&tamanho=1&pagina=2");
        Assert.Equal((2, ids[0]), (pagina.Total, Assert.Single(pagina.Itens).RegistroId)); // o mais novo primeiro

        Assert.Equal(2, (await Listar("tabela=cliente&de=2026-03-10&ate=2026-03-10")).Total);
        Assert.Equal(0, (await Listar("tabela=cliente&de=2026-03-11")).Total);
        Assert.Equal(0, (await Listar("tabela=cliente&ate=2026-03-09")).Total);
        Assert.Equal(0, (await Listar("tabela=cliente&ate=2000-01-01T00:00:00Z")).Total);
        Assert.Equal(0, (await Listar("tabela=cliente&de=2999-01-01")).Total);

        var autor = daCarla.UsuarioId!.Value;
        Assert.Equal(2, (await Listar($"tabela=cliente&usuarioId={autor}&acao=criou")).Total);
        Assert.Equal(0, (await Listar($"tabela=cliente&usuarioId={Guid.NewGuid()}")).Total);
        Assert.Equal(0, (await Listar("tabela=cliente&acao=excluiu")).Total);

        foreach (var invalido in new[] { "usuarioId=1", "acao=apagou", "tabela=nada", "registroId=1", "de=ontem", "ate=31/12/2026", "ate=9999-12-31", "de=2026-02-01&ate=2026-01-01" })
            Assert.Equal(HttpStatusCode.UnprocessableEntity, (await admin.GetAsync("/api/v1/auditoria?" + invalido)).StatusCode);
    }

    [Fact]
    public async Task auditoria_so_admin()
    {
        await using var api = new ApiFactory(await banco.CriarBancoAsync());
        var admin = Pessoa(api, "admin");

        foreach (var url in new[] { "/api/v1/auditoria", "/api/v1/usuarios" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await Pessoa(api, "papeleiro").GetAsync(url)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(url)).StatusCode);
        }
        var usuarios = await ObterAsync<ListaPaginada<UsuarioNaListaResposta>>(admin, "/api/v1/usuarios");
        Assert.Contains(usuarios.Itens, u => u.Papeis.SequenceEqual(["admin"]));
    }

    private sealed class Captura : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Linhas { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Linhas.Enqueue(formatter(state, exception) + " " + exception);
        public void Dispose() { }
    }

    [Fact]
    public async Task log_sem_email_nem_texto()
    {
        var captura = new Captura();
        await using var api = new ApiFactory(await banco.CriarBancoAsync());
        await using var comLog = api.WithWebHostBuilder(b => b.ConfigureServices(s => s.AddSingleton<ILoggerProvider>(captura)));
        var cenario = await SemearAsync(api);
        var ana = comLog.CreateClient();
        ana.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", GeradorDeToken.GerarCliente(Guid.NewGuid(), "Ana", "ana@exemplo.com"));

        await ana.PostAsJsonAsync("/api/v1/pedidos",
            new PedidoEntrada(Itens: [new(cenario.Modelo, 1, [cenario.Azul], new("segredo da capa"))]));
        await ana.PostAsJsonAsync("/api/v1/eu/dados", new PedidoDeDadosEntrada("copia"));
        // Como um erro de biblioteca que traz o dado junto, na mensagem e na exceção.
        var log = comLog.Services.GetRequiredService<ILogger<SegurancaTestes>>();
        var id = Guid.Parse("12345678-1234-1234-1234-123456789012");
        log.LogError(new InvalidOperationException("Recusado: bia@exemplo.com.br, CPF 123.456.789-09"),
            "Falha para {Email} e {Telefone} no registro {Id}", "carla@exemplo.com", "(11) 98765-4321", id);
        log.LogWarning("GET /api/v1/clientes?q=duda%40exemplo.com");

        var tudo = string.Join('\n', captura.Linhas);
        foreach (var dado in new[] { "ana@exemplo.com", "segredo da capa", "bia@exemplo.com", "123.456.789-09", "carla@exemplo.com", "98765-4321", "duda%40" })
            Assert.DoesNotContain(dado, tudo);
        Assert.Contains(id.ToString(), tudo);
        Assert.Contains("InvalidOperationException", tudo);
    }
}
