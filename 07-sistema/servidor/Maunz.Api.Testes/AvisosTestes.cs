using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Maunz.Api.Modulos.Avisos;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Npgsql;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>Um SMTP falso (Mailpit), com API para ler o que chegou.</summary>
public sealed class SmtpFalso : IAsyncLifetime
{
    private readonly IContainer _container = new ContainerBuilder("axllent/mailpit:v1.35.1")
        .WithPortBinding(1025, true).WithPortBinding(8025, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/api/v1/messages")))
        .Build();

    private HttpClient? _http;

    public string Servidor => _container.Hostname;
    public int Porta => _container.GetMappedPublicPort(1025);
    private HttpClient Http => _http ??= new() { BaseAddress = new($"http://{Servidor}:{_container.GetMappedPublicPort(8025)}") };

    public Task InitializeAsync() => _container.StartAsync();
    public Task DisposeAsync() => _container.DisposeAsync().AsTask();

    public async Task LimparAsync() => (await Http.DeleteAsync("/api/v1/messages")).EnsureSuccessStatusCode();

    /// <summary>Destinatário, assunto e texto de cada e-mail recebido.</summary>
    public async Task<List<(string Para, string Assunto, string Texto)>> RecebidosAsync()
    {
        var lista = await Http.GetFromJsonAsync<JsonElement>("/api/v1/messages?limit=200");
        var emails = new List<(string, string, string)>();
        foreach (var m in lista.GetProperty("messages").EnumerateArray())
        {
            var um = await Http.GetFromJsonAsync<JsonElement>($"/api/v1/message/{m.GetProperty("ID").GetString()}");
            emails.Add((um.GetProperty("To")[0].GetProperty("Address").GetString()!, um.GetProperty("Subject").GetString()!, um.GetProperty("Text").GetString()!));
        }
        return emails;
    }
}

/// <summary>Avisos por e-mail (S4 P6): CA98.</summary>
[Collection(BancoColecao.Nome)]
public sealed class AvisosTestes(BancoFixture banco, SmtpFalso smtp) : IClassFixture<SmtpFalso>, IAsyncLifetime
{
    private const int PortaFechada = 1;
    private readonly Relogio _relogio = new();
    private string _conexao = null!;
    private ApiFactory _api = null!;

    public async Task InitializeAsync()
    {
        await smtp.LimparAsync();
        _conexao = await banco.CriarBancoAsync();
        _api = new ApiFactory(_conexao, _relogio, Email(PortaFechada));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private Dictionary<string, string?> Email(int porta) => new()
    {
        ["Email:Servidor"] = smtp.Servidor,
        ["Email:Porta"] = porta.ToString(),
        ["Email:Seguranca"] = "None",
        ["Email:Remetente"] = "nao-responda@exemplo.com",
    };

    private sealed class Relogio : TimeProvider
    {
        public DateTimeOffset Agora { get; set; } = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    /// <summary>Uma cliente envia um pedido: gera o aviso para o papeleiro.</summary>
    private async Task<PedidoResposta> EnviarPedidoAsync(ApiFactory api)
    {
        var papeleiro = api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
        (await papeleiro.GetAsync("/api/v1/eu")).EnsureSuccessStatusCode();
        var cenario = await CenarioDePedido.SemearAsync(api);
        var ana = api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Ana Souza", "ana@exemplo.com"));
        var p = await LerAsync<PedidoResposta>(await ana.PostAsJsonAsync("/api/v1/pedidos", new PedidoEntrada(Itens: [cenario.Item()])), HttpStatusCode.Created);
        return await LerAsync<PedidoResposta>(await ana.PostAsJsonAsync($"/api/v1/pedidos/{p.Id}/envio", new EnvioEntrada(true, p.Total, p.Versao)));
    }

    private async Task<int> DespacharAsync()
    {
        await using var escopo = _api.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<Despachante>().EnviarPendentesAsync(default);
    }

    private Task<Notificacao> AvisoAsync() => _api.NoBancoAsync(b => b.Notificacoes.AsNoTracking().SingleAsync());

    private void Porta(int porta) => _api.Services.GetRequiredService<IOptions<OpcoesEmail>>().Value.Porta = porta;

    [Fact]
    public async Task Ca98_com_o_email_fora_o_pedido_muda_e_o_aviso_sai_depois_com_espera_crescente()
    {
        var pedido = await EnviarPedidoAsync(_api);
        Assert.Equal("enviado", pedido.Situacao);

        foreach (var (tentativa, espera) in new[] { (1, 1), (2, 2), (3, 4) })
        {
            Assert.Equal(0, await DespacharAsync());
            var falho = await AvisoAsync();
            Assert.Equal((tentativa, _relogio.Agora.AddMinutes(espera)), ((int)falho.Tentativas, falho.ProximaTentativaEm));
            Assert.Null(falho.EnviadoEm);
            Assert.NotEmpty(falho.UltimoErro!);

            _relogio.Agora = _relogio.Agora.AddMinutes(espera).AddSeconds(-1); // antes da hora não tenta
            Assert.Equal(0, await DespacharAsync());
            Assert.Equal(tentativa, (await AvisoAsync()).Tentativas);
            _relogio.Agora = _relogio.Agora.AddSeconds(1);
        }

        Porta(smtp.Porta);
        Assert.Equal(1, await DespacharAsync());
        Assert.Equal(0, await DespacharAsync());

        var saiu = await AvisoAsync();
        Assert.Equal((4, (DateTimeOffset?)_relogio.Agora, (string?)null), ((int)saiu.Tentativas, saiu.EnviadoEm, saiu.UltimoErro));
        var email = Assert.Single(await smtp.RecebidosAsync());
        Assert.Equal(("beto@exemplo.com", $"Pedido nº {pedido.Numero} foi enviado e espera a avaliação"), (email.Para, email.Assunto));
        // Sem nome do cliente nem valores.
        Assert.DoesNotContain("Ana", email.Texto);
        Assert.DoesNotContain("R$", email.Texto);
    }

    [Fact]
    public async Task Dois_despachantes_nao_enviam_o_mesmo_aviso()
    {
        var pedido = await EnviarPedidoAsync(_api);
        await _api.NoBancoAsync(async b =>
        {
            var usuario = (await b.Notificacoes.SingleAsync()).UsuarioId;
            b.AddRange(Enumerable.Range(0, 29).Select(_ => new Notificacao(usuario, pedido.Id, "pedido_enviado", _relogio.Agora)));
            return await b.SaveChangesAsync();
        });
        Porta(smtp.Porta);

        var enviados = await Task.WhenAll(Task.Run(DespacharAsync), Task.Run(DespacharAsync));

        Assert.Equal(30, enviados.Sum());
        Assert.Equal(30, (await smtp.RecebidosAsync()).Count);
        Assert.True(await _api.NoBancoAsync(b => b.Notificacoes.AllAsync(n => n.EnviadoEm != null && n.Tentativas == 1)));
    }

    [Fact]
    public async Task A_tarefa_agendada_envia_sozinha()
    {
        await using var agendada = new ApiFactory(_conexao, extra: Agendado());

        await EnviarPedidoAsync(agendada);

        await EsperarAsync(async () => (await smtp.RecebidosAsync()).Count > 0);
        Assert.Single(await smtp.RecebidosAsync());
    }

    [Fact]
    public async Task Rodada_que_falha_no_banco_nao_para_o_envio()
    {
        await EnviarPedidoAsync(_api); // o aviso fica na fila: esta API não agenda
        var nome = new NpgsqlConnectionStringBuilder(_conexao).Database!;
        var falhas = new Falhas();
        await DeixarConectarAsync(nome, false); // o banco "cai": conexões derrubadas e novas recusadas
        var config = Agendado();
        config["Banco:MigrarAoIniciar"] = "false";
        await using var fabrica = new ApiFactory(_conexao, extra: config);
        await using var agendada = fabrica.WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(falhas)));
        _ = agendada.Services; // liga a API

        await EsperarAsync(() => Task.FromResult(falhas.Total >= 2));
        Assert.True(falhas.Total >= 2);
        Assert.Empty(await smtp.RecebidosAsync());
        await DeixarConectarAsync(nome, true);

        await EsperarAsync(async () => (await smtp.RecebidosAsync()).Count > 0);
        Assert.Single(await smtp.RecebidosAsync());
    }

    private Dictionary<string, string?> Agendado()
    {
        var config = Email(smtp.Porta);
        config["Avisos:Agendar"] = "true";
        config["Avisos:IntervaloSegundos"] = "1";
        return config;
    }

    private static async Task EsperarAsync(Func<Task<bool>> pronto)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (!await pronto() && DateTime.UtcNow < limite) await Task.Delay(200);
    }

    private async Task DeixarConectarAsync(string nome, bool sim)
    {
        var admin = new NpgsqlConnectionStringBuilder(_conexao) { Database = "postgres" }.ConnectionString;
        await using var conexao = new NpgsqlConnection(admin);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand($"""
            ALTER DATABASE {nome} ALLOW_CONNECTIONS {sim};
            SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = '{nome}';
            """, conexao);
        await comando.ExecuteNonQueryAsync();
    }

    /// <summary>Conta os erros registrados pelo envio agendado.</summary>
    private sealed class Falhas : ILoggerProvider, ILogger
    {
        private int _total;
        public int Total => Volatile.Read(ref _total);
        public ILogger CreateLogger(string categoria) => categoria == typeof(EnvioDeAvisos).FullName ? this : NullLogger.Instance;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel nivel) => true;
        public void Log<TState>(LogLevel nivel, EventId id, TState estado, Exception? erro, Func<TState, Exception?, string> texto)
        {
            if (nivel >= LogLevel.Error) Interlocked.Increment(ref _total);
        }
        public void Dispose() { }
    }
}
