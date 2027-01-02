using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Arquivos.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Privacidade.Aplicacao;
using Maunz.Api.Modulos.Privacidade.Entrega;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using NetVips;
using Npgsql;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>Exclusão e anonimização (S6 P3: CA113 a CA115, RN65, RN74), com PostgreSQL e MinIO reais e o Keycloak falso.</summary>
public sealed class AnonimizacaoTestes(BancoFixture banco, MinioFixture minio) : IAsyncLifetime, IClassFixture<MinioFixture>, IClassFixture<BancoFixture>
{
    private const string Meus = "/api/v1/eu/dados", Pedidos = "/api/v1/pedidos", Fila = "/api/v1/pedidos-de-dados";
    private const string Texto = "segredo-da-ana";

    private sealed class KeycloakFalso : IContasNoKeycloak
    {
        public List<Guid> Removidas { get; } = [];
        public bool Falha { get; set; }

        public Task<bool> RemoverAsync(Guid sub, CancellationToken ct)
        {
            if (!Falha) Removidas.Add(sub);
            return Task.FromResult(!Falha);
        }
    }

    private readonly KeycloakFalso _keycloak = new();
    private readonly Guid _subDaAna = Guid.NewGuid();
    private ApiFactory _api = null!;
    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> _app = null!;
    private CenarioDePedido _c = null!;
    private HttpClient _ana = null!, _papeleiro = null!;

    public async Task InitializeAsync()
    {
        _api = new ApiFactory(await banco.CriarBancoAsync(), extra: minio.Configuracao(300));
        _app = _api.WithWebHostBuilder(b => Microsoft.AspNetCore.TestHost.WebHostBuilderExtensions.ConfigureTestServices(b,
            s => s.AddSingleton<IContasNoKeycloak>(_keycloak)));
        _c = await SemearAsync(_api);
        await _api.NoBancoAsync(async b =>
        {
            var parte = new Parte(Guid.NewGuid(), _c.Modelo, "fundo", "Foto de fundo", PermissaoParte.Livre, false, 2);
            b.AddRange(parte, new AreaPersonalizavel(Guid.NewGuid(), parte.Id, FacePeca.Frente, TipoArea.Imagem, 0m, 0m, 254m, 254m, true, false, 1, null, null, null));
            return await b.SaveChangesAsync();
        });
        _ana = Cliente(GeradorDeToken.GerarCliente(_subDaAna, "Ana Souza", "ana@exemplo.com"));
        _papeleiro = Cliente(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
    }

    public async Task DisposeAsync()
    {
        await _app.DisposeAsync();
        await _api.DisposeAsync();
    }

    private HttpClient Cliente(string token)
    {
        var cliente = _app.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return cliente;
    }

    private static async Task<Guid> FotoAsync(HttpClient quem)
    {
        using var preta = Image.Black(40, 30, bands: 3);
        var arquivo = new ByteArrayContent(preta.JpegsaveBuffer());
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return (await LerAsync<ArquivoResposta>(await quem.PostAsync("/api/v1/arquivos", new MultipartFormDataContent { { arquivo, "arquivo", "f.jpg" } }),
            HttpStatusCode.Created)).Id;
    }

    /// <summary>Pedido da Ana com foto, texto e comentário; aceito, com cobrança, recebimento, devolução, textos livres e aviso, e entregue.</summary>
    private async Task<Guid> PedidoEntregueAsync()
    {
        var foto = await FotoAsync(_ana);
        var pedido = await LerAsync<PedidoResposta>(await _ana.PostAsJsonAsync(Pedidos,
            new PedidoEntrada(Itens: [new(_c.Modelo, 1, [_c.Azul], new(Texto, new(Frente: new(foto))))])), HttpStatusCode.Created);
        var comentario = await _ana.PostAsJsonAsync($"{Pedidos}/{pedido.Id}/comentarios", new ComentarioEntrada(Texto));
        Assert.True(comentario.IsSuccessStatusCode, await comentario.Content.ReadAsStringAsync());
        await _api.NoBancoAsync(async b =>
        {
            var agora = DateTimeOffset.UtcNow;
            var hoje = DateOnly.FromDateTime(agora.UtcDateTime);
            var usuario = await b.Clientes.Select(c => c.UsuarioId).SingleAsync(c => c != null);
            var versao = await b.PedidoVersoes.Where(v => v.PedidoId == pedido.Id).Select(v => v.Id).SingleAsync();
            var conta = new ContaReceber(pedido.Id, TipoCobranca.Sinal, 40m, null, null, agora);
            var solicitacao = new Solicitacao(pedido.Id, versao, TipoSolicitacao.Alteracao, Texto, agora);
            solicitacao.Negar(Texto, null, agora);
            var aviso = new Notificacao(usuario!.Value, pedido.Id, "pedido_pronto", agora);
            aviso.Falhou("caixa ana@exemplo.com cheia", agora);
            b.AddRange(conta, solicitacao, aviso);
            await b.SaveChangesAsync();
            var recebimento = new Recebimento(conta.Id, 40m, FormaRecebimento.Pix, 1, hoje, "chave-r", null, agora);
            b.AddRange(recebimento,
                new Devolucao(pedido.Id, 25m, FormaRecebimento.Pix, hoje, CausaDevolucao.DesistenciaDepoisCompra, 15m, Texto, "chave-d", null, agora));
            await b.SaveChangesAsync();
            await b.Database.ExecuteSqlAsync($"UPDATE recebimento SET estornado_em = now(), estornado_por = {usuario}, motivo_estorno = {Texto} WHERE id = {recebimento.Id}");
            await b.Database.ExecuteSqlAsync($"UPDATE pedido SET status = 'entregue', entregue_em = now() WHERE id = {pedido.Id}");
            await b.Database.ExecuteSqlAsync($"INSERT INTO historico_status (id, pedido_id, de, para, observacao, criado_em) VALUES (gen_random_uuid(), {pedido.Id}, 'pronto', 'entregue', {Texto}, now())");
            await b.Database.ExecuteSqlAsync($"UPDATE cliente SET cpf = '12345678901', telefone = '11988887777', observacao = {Texto}");
            await b.Database.ExecuteSqlAsync($"UPDATE pedido_versao SET aceito_papeleiro_em = now() WHERE id = {versao}");
            return 0;
        });
        return foto;
    }

    private Task<Cliente> CadastroAsync() => _api.NoBancoAsync(b => b.Clientes.IgnoreQueryFilters().AsNoTracking().SingleAsync());

    private async Task<HttpResponseMessage> AnonimizarAsync(int? versao = null) =>
        await _papeleiro.PostAsJsonAsync($"/api/v1/clientes/{(await CadastroAsync()).Id}/anonimizacao",
            new AnonimizacaoEntrada(versao ?? (await CadastroAsync()).Versao, true));

    private Task<AnonimizacaoResposta> FeitaAsync() => AnonimizarAsync().ContinueWith(r => LerAsync<AnonimizacaoResposta>(r.Result)).Unwrap();

    /// <summary>Todas as linhas de todas as tabelas, como JSON.</summary>
    private Task<string> VarreduraAsync() => _api.NoBancoAsync(async b =>
    {
        var tabelas = await b.Database.SqlQueryRaw<string>(
            "SELECT table_name::text AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public' AND table_type = 'BASE TABLE'").ToListAsync();
        var tudo = new System.Text.StringBuilder();
        foreach (var tabela in tabelas)
#pragma warning disable EF1002 // nome vindo do catálogo do próprio banco
            foreach (var linha in await b.Database.SqlQueryRaw<string>($"SELECT row_to_json(t)::text AS \"Value\" FROM \"{tabela}\" t").ToListAsync())
#pragma warning restore EF1002
                tudo.Append(tabela).Append(' ').AppendLine(linha);
        return tudo.ToString();
    });

    private static readonly string[] Pessoais = ["Ana Souza", "ana@exemplo.com", "12345678901", "11988887777", Texto];

    [Fact]
    public async Task anonimiza_varredura_de_todas_as_tabelas()
    {
        var foto = await PedidoEntregueAsync();
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE arquivo SET erro_exclusao = {Texto}, tentativas_exclusao = 1"));
        var antes = await VarreduraAsync();
        Assert.All(Pessoais, p => Assert.Contains(p, antes));
        var link = (await LerAsync<LinkTemporario>(await _ana.GetAsync($"/api/v1/arquivos/{foto}/link"))).Url;

        var resposta = await FeitaAsync();

        Assert.Equal("removida", resposta.Conta);
        Assert.Equal([_subDaAna], _keycloak.Removidas);
        var depois = await VarreduraAsync();
        Assert.All(Pessoais, p => Assert.DoesNotContain(p, depois));
        Assert.NotNull(await _api.NoBancoAsync(b => b.Arquivos.Where(a => a.Id == foto).Select(a => a.ExcluidoEm).SingleAsync()));
        using var fora = new HttpClient();
        Assert.Equal(HttpStatusCode.NotFound, (await fora.GetAsync(link)).StatusCode);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Notificacoes.CountAsync(n => n.EnviadoEm == null && n.UltimoErro != null)));
        // O token ainda válido não devolve o nome e o e-mail.
        Assert.Equal(HttpStatusCode.Forbidden, (await _ana.GetAsync("/api/v1/eu")).StatusCode);
        Assert.DoesNotContain("ana@exemplo.com", await VarreduraAsync());
        // O pedido continua legível para a papelaria.
        var pedido = await _api.NoBancoAsync(b => b.Pedidos.Select(p => p.Id).SingleAsync());
        Assert.Equal(HttpStatusCode.OK, (await _papeleiro.GetAsync($"{Pedidos}/{pedido}")).StatusCode);
    }

    [Fact]
    public async Task financeiro_intacto()
    {
        await PedidoEntregueAsync();
        Task<string> ValoresAsync() => _api.NoBancoAsync(async b => System.Text.Json.JsonSerializer.Serialize(new
        {
            versoes = await b.PedidoVersoes.Select(v => new { v.Id, v.Total, v.Ajuste }).ToListAsync(),
            contas = await b.ContasReceber.Select(c => new { c.Id, c.Valor, c.CanceladaEm }).ToListAsync(),
            recebimentos = await b.Recebimentos.Select(r => new { r.Id, r.Valor, r.EstornadoEm }).ToListAsync(),
            devolucoes = await b.Devolucoes.Select(d => new { d.Id, d.Valor, d.CustoRetido }).ToListAsync(),
        }));
        var antes = await ValoresAsync();

        await FeitaAsync();

        Assert.Equal(antes, await ValoresAsync());
    }

    [Fact]
    public async Task auditoria_sem_dado_pessoal()
    {
        await PedidoEntregueAsync();

        await FeitaAsync();

        var linhas = (await VarreduraAsync()).Split('\n').Where(l => l.StartsWith("auditoria ")).ToList();
        Assert.Contains(linhas, l => l.Contains("\"cliente\""));
        Assert.All(Pessoais, p => Assert.DoesNotContain(linhas, l => l.Contains(p)));
    }

    [Fact]
    public async Task pedido_aberto_409()
    {
        await LerAsync<PedidoResposta>(await _ana.PostAsJsonAsync(Pedidos, new PedidoEntrada(Itens: [_c.Item()])), HttpStatusCode.Created);

        Assert.Equal(HttpStatusCode.Conflict, (await AnonimizarAsync()).StatusCode);
        Assert.Equal("ana@exemplo.com", (await CadastroAsync()).Email);
        Assert.Empty(_keycloak.Removidas);
    }

    [Fact]
    public async Task repetir_sem_efeito()
    {
        await PedidoEntregueAsync();
        _keycloak.Falha = true;
        var primeira = await FeitaAsync();
        Assert.Equal("pendente", primeira.Conta);
        var antes = await VarreduraAsync();

        _keycloak.Falha = false;
        var segunda = await LerAsync<AnonimizacaoResposta>(await AnonimizarAsync(versao: 1)); // versão velha não importa

        Assert.Equal("removida", segunda.Conta);
        Assert.Equal(primeira.AnonimizadoEm, segunda.AnonimizadoEm, TimeSpan.FromMilliseconds(1));
        Assert.Equal(antes, await VarreduraAsync());
    }

    [Fact]
    public async Task repetir_remove_a_conta_nao_ligada_de_mesmo_email()
    {
        var sub = Guid.NewGuid();
        var semConfirmar = Cliente(GeradorDeToken.GerarCliente(sub, "Caio", "caio@exemplo.com", confirmado: false));
        Assert.Equal(HttpStatusCode.OK, (await semConfirmar.GetAsync("/api/v1/eu")).StatusCode);
        await _api.NoBancoAsync(async b =>
        {
            b.Add(new Cliente("Caio", "caio@exemplo.com", null, null, null, null, DateTimeOffset.UtcNow));
            return await b.SaveChangesAsync();
        });
        _keycloak.Falha = true;
        Assert.Equal("pendente", (await FeitaAsync()).Conta);

        _keycloak.Falha = false;

        Assert.Equal("removida", (await FeitaAsync()).Conta);
        Assert.Equal([sub], _keycloak.Removidas);
    }

    [Fact]
    public async Task armazenamento_fora_503_sem_gravar() // CA168
    {
        await PedidoEntregueAsync();
        Assert.Equal(HttpStatusCode.OK, (await _papeleiro.GetAsync(Fila)).StatusCode); // cria o usuário do papeleiro antes da foto do banco
        var cadastro = await CadastroAsync();
        var antes = await VarreduraAsync();
        await using var semArmazenamento = _app.WithWebHostBuilder(b => Microsoft.AspNetCore.TestHost.WebHostBuilderExtensions.ConfigureTestServices(b,
            s => s.PostConfigure<OpcoesArmazenamento>(o => o.Endereco = "http://127.0.0.1:1")));
        var papeleiro = semArmazenamento.CreateClient();
        papeleiro.DefaultRequestHeaders.Authorization = _papeleiro.DefaultRequestHeaders.Authorization;

        var resposta = await papeleiro.PostAsJsonAsync($"/api/v1/clientes/{cadastro.Id}/anonimizacao", new AnonimizacaoEntrada(cadastro.Versao, true));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, resposta.StatusCode);
        Assert.Equal(antes, await VarreduraAsync());
        Assert.Empty(_keycloak.Removidas);
    }

    [Fact]
    public async Task conta_da_equipe_fica_so_desligada() // CA169
    {
        await PedidoEntregueAsync();
        await _api.NoBancoAsync(async b =>
        {
            var usuario = await b.Usuarios.Include(u => u.Papeis).SingleAsync(u => u.KeycloakSub == _subDaAna);
            usuario.SincronizarPapeis(new HashSet<PapelAcesso> { PapelAcesso.Cliente, PapelAcesso.Papeleiro }, DateTimeOffset.UtcNow);
            return await b.SaveChangesAsync();
        });

        Assert.Equal("mantida", (await FeitaAsync()).Conta);
        Assert.Equal("mantida", (await FeitaAsync()).Conta); // repetir

        Assert.Empty(_keycloak.Removidas);
        Assert.Null((await CadastroAsync()).UsuarioId);
        var conta = await _api.NoBancoAsync(b => b.Usuarios.AsNoTracking().SingleAsync(u => u.KeycloakSub == _subDaAna));
        Assert.Equal(("Ana Souza", "ana@exemplo.com", true), (conta.Nome, conta.Email, conta.Ativo));
    }

    [Fact]
    public async Task foto_de_outro_cliente_fica() // CA170
    {
        var foto = await PedidoEntregueAsync();
        var bia = Cliente(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Bia", "bia@exemplo.com"));
        var dela = await LerAsync<PedidoResposta>(await bia.PostAsJsonAsync(Pedidos, new PedidoEntrada(Itens: [_c.Item()])), HttpStatusCode.Created);
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"""
            INSERT INTO item_arquivo (item_id, arquivo_id)
            SELECT i.id, {foto} FROM item_versao i JOIN pedido_versao v ON v.id = i.versao_id WHERE v.pedido_id = {dela.Id}
            """));
        var ana = await _api.NoBancoAsync(b => b.Clientes.Where(c => c.Email == "ana@exemplo.com").Select(c => new { c.Id, c.Versao }).SingleAsync());

        await LerAsync<AnonimizacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/clientes/{ana.Id}/anonimizacao",
            new AnonimizacaoEntrada(ana.Versao, true)));

        Assert.Null(await _api.NoBancoAsync(b => b.Arquivos.Where(a => a.Id == foto).Select(a => a.ExcluidoEm).SingleAsync()));
        var link = (await LerAsync<LinkTemporario>(await _papeleiro.GetAsync($"/api/v1/arquivos/{foto}/link"))).Url;
        using var fora = new HttpClient();
        Assert.Equal(HttpStatusCode.OK, (await fora.GetAsync(link)).StatusCode);
    }

    private sealed class HttpFora : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage pedido, CancellationToken ct) =>
            throw new HttpRequestException("conexão recusada");
    }

    [Fact]
    public async Task keycloak_fora_devolve_falso()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Autenticacao:Authority"] = "http://keycloak.teste/realms/maunz" }).Build();
        using var http = new HttpClient(new HttpFora());
        var contas = new ContasNoKeycloak(http, Options.Create(new OpcoesKeycloakAdmin { ClientId = "a", ClientSecret = "b" }), config,
            NullLogger<ContasNoKeycloak>.Instance);

        Assert.False(await contas.RemoverAsync(Guid.NewGuid(), default));
    }

    [Fact]
    public async Task versao_antiga_409()
    {
        await PedidoEntregueAsync();
        var versao = (await CadastroAsync()).Versao;

        Assert.Equal(HttpStatusCode.Conflict, (await AnonimizarAsync(versao + 1)).StatusCode);
        Assert.Null((await CadastroAsync()).AnonimizadoEm);
    }

    [Fact]
    public async Task gatilho_sem_variavel_recusa()
    {
        await PedidoEntregueAsync();

        foreach (var sql in new[]
        {
            "UPDATE item_versao SET personalizacao = '{}'",
            "UPDATE historico_status SET observacao = NULL",
            "UPDATE devolucao SET motivo = 'Removido.'",
            "UPDATE recebimento SET motivo_estorno = 'Removido.'",
            // Mesmo com a variável, só as colunas de texto.
            "SET maunz.anonimizacao = 'on'; UPDATE item_versao SET quantidade = 9",
            "SET maunz.anonimizacao = 'on'; UPDATE devolucao SET valor = 1",
            "SET maunz.anonimizacao = 'on'; UPDATE recebimento SET valor = 1",
        })
            await Assert.ThrowsAsync<PostgresException>(() => _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync(sql.Replace("{", "{{").Replace("}", "}}"))));
    }

    [Fact]
    public async Task ligar_variavel_fora_da_funcao_nao_libera() // BUG04
    {
        await PedidoEntregueAsync();
        var antes = await VarreduraAsync();

        var passaram = new List<string>();
        foreach (var sql in new[]
        {
            """UPDATE item_versao SET personalizacao = '{"versao_formato":1}' WHERE versao_id IN (SELECT id FROM pedido_versao WHERE aceito_papeleiro_em IS NOT NULL)""",
            "UPDATE historico_status SET observacao = NULL WHERE observacao IS NOT NULL",
            "UPDATE recebimento SET motivo_estorno = 'Removido.' WHERE motivo_estorno IS NOT NULL",
            "UPDATE devolucao SET motivo = 'Removido.'",
        })
        {
#pragma warning disable EF1003 // SQL fixo, escrito aqui
            var erro = await Record.ExceptionAsync(() => _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync(
                "SET LOCAL maunz.anonimizacao = 'on'; " + sql.Replace("{", "{{").Replace("}", "}}"))));
#pragma warning restore EF1003
            if (erro is not PostgresException) passaram.Add(erro?.Message ?? sql);
        }

        Assert.Empty(passaram);
        Assert.Equal(antes, await VarreduraAsync());
    }

    [Fact]
    public async Task funcao_recusa_cliente_nao_anonimizado() // BUG04
    {
        await PedidoEntregueAsync();
        var cliente = (await CadastroAsync()).Id;
        var antes = await VarreduraAsync();

        var erro = await Assert.ThrowsAsync<PostgresException>(() =>
            _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"SELECT anonimizar_textos_protegidos({cliente})")));

        Assert.Equal(PostgresErrorCodes.RaiseException, erro.SqlState); // recusa da função, não "função não existe"
        Assert.Equal(antes, await VarreduraAsync());
    }

    [Fact]
    public async Task pendente_ate_o_papeleiro_confirmar()
    {
        var pedido = await LerAsync<PedidoDeDadosResposta>(await _ana.PostAsJsonAsync(Meus, new PedidoDeDadosEntrada("exclusao")), HttpStatusCode.Created);
        Assert.Equal("pendente", pedido.Status);
        Assert.Null((await CadastroAsync()).AnonimizadoEm);
        Assert.Equal(HttpStatusCode.Conflict, (await _ana.PostAsJsonAsync(Meus, new PedidoDeDadosEntrada("exclusao"))).StatusCode);
        var fila = await LerAsync<ListaPaginada<PedidoDeDadosNaFilaResposta>>(await _papeleiro.GetAsync($"{Fila}?status=pendente"));
        var item = Assert.Single(fila.Itens);
        Assert.Equal("Ana Souza", item.Cliente);

        await LerAsync<AnonimizacaoResposta>(await _papeleiro.PostAsJsonAsync($"/api/v1/clientes/{item.ClienteId}/anonimizacao",
            new AnonimizacaoEntrada(item.ClienteVersao, true)));

        Assert.Equal("concluido", await _api.NoBancoAsync(b => b.PedidosTitular.Select(p => p.Status).SingleAsync()));
        Assert.Equal(HttpStatusCode.Conflict, (await _papeleiro.PostAsJsonAsync($"{Fila}/{pedido.Id}/recusa", new RecusaEntrada("x"))).StatusCode);
    }

    [Fact]
    public async Task recusa_e_acessos()
    {
        var pedido = await LerAsync<PedidoDeDadosResposta>(await _ana.PostAsJsonAsync(Meus, new PedidoDeDadosEntrada("exclusao")), HttpStatusCode.Created);
        var cliente = (await CadastroAsync()).Id;
        var rota = $"/api/v1/clientes/{cliente}/anonimizacao";

        Assert.Equal(HttpStatusCode.Forbidden, (await _ana.GetAsync(Fila)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _ana.PostAsJsonAsync(rota, new AnonimizacaoEntrada(1, true))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _ana.PostAsJsonAsync($"{Fila}/{pedido.Id}/recusa", new RecusaEntrada("x"))).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _app.CreateClient().PostAsJsonAsync(rota, new AnonimizacaoEntrada(1, true))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _papeleiro.PostAsJsonAsync(rota, new AnonimizacaoEntrada(1, false))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _papeleiro.PostAsJsonAsync(rota, new AnonimizacaoEntrada(null, true))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _papeleiro.PostAsJsonAsync($"/api/v1/clientes/{Guid.NewGuid()}/anonimizacao",
            new AnonimizacaoEntrada(1, true))).StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _papeleiro.PostAsJsonAsync($"{Fila}/{pedido.Id}/recusa", new RecusaEntrada(" "))).StatusCode);

        for (var i = 0; i < 2; i++)
            Assert.Equal("recusado", (await LerAsync<PedidoDeDadosResposta>(
                await _papeleiro.PostAsJsonAsync($"{Fila}/{pedido.Id}/recusa", new RecusaEntrada("há um pedido a retirar")))).Status);
        Assert.Equal("há um pedido a retirar", (await LerAsync<PedidoDeDadosResposta>(await _ana.GetAsync($"{Meus}/{pedido.Id}"))).Motivo);
        Assert.Null((await CadastroAsync()).AnonimizadoEm);
    }
}
