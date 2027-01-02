using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Arquivos.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetVips;
using static Maunz.Api.Testes.Apoio.CenarioDePedido;

namespace Maunz.Api.Testes;

/// <summary>Rotina de exclusão das fotos (S6 P1: CA12, CA110, CA111), com PostgreSQL e MinIO reais.</summary>
public sealed class ExclusaoDeFotosTestes(BancoFixture banco, MinioFixture minio) : IAsyncLifetime, IClassFixture<MinioFixture>, IClassFixture<BancoFixture>
{
    private const string Rota = "/api/v1/pedidos", Arquivos = "/api/v1/arquivos";

    private sealed class Relogio : TimeProvider
    {
        public DateTimeOffset Agora = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Agora;
    }

    private readonly Relogio _relogio = new();
    private ApiFactory _api = null!;
    private string _conexao = null!;
    private CenarioDePedido _c = null!;
    private HttpClient _ana = null!, _papeleiro = null!;
    private static readonly HttpClient Navegador = new();

    public async Task InitializeAsync()
    {
        var config = minio.Configuracao(300);
        config["Fotos:SimularExclusao"] = "false";
        _conexao = await banco.CriarBancoAsync();
        _api = new ApiFactory(_conexao, _relogio, config);
        _c = await SemearAsync(_api);
        await _api.NoBancoAsync(async b =>
        {
            var parte = new Parte(Guid.NewGuid(), _c.Modelo, "fundo", "Foto de fundo", PermissaoParte.Livre, false, 2);
            b.AddRange(parte, new AreaPersonalizavel(Guid.NewGuid(), parte.Id, FacePeca.Frente, TipoArea.Imagem, 0m, 0m, 254m, 254m, true, false, 1, null, null, null));
            return await b.SaveChangesAsync();
        });
        _ana = _api.ClienteCom(GeradorDeToken.GerarCliente(Guid.NewGuid(), "Ana", "ana@exemplo.com"));
        _papeleiro = _api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Beto", "beto@exemplo.com", "papeleiro"));
    }

    public async Task DisposeAsync() => await _api.DisposeAsync();

    private async Task<ArquivoResposta> FotoAsync(string tipo = "foto")
    {
        using var preta = Image.Black(40, 30, bands: 3);
        var arquivo = new ByteArrayContent(preta.JpegsaveBuffer());
        arquivo.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return await LerAsync<ArquivoResposta>(await _ana.PostAsync(Arquivos, new MultipartFormDataContent { { arquivo, "arquivo", "f.jpg" }, { new StringContent(tipo), "tipo" } }),
            HttpStatusCode.Created);
    }

    private async Task<PedidoResposta> PedidoAsync(Guid foto) => await LerAsync<PedidoResposta>(await _ana.PostAsJsonAsync(Rota,
        new PedidoEntrada(Itens: [new(_c.Modelo, 1, [_c.Azul], new(null, new(Frente: new(foto))))])), HttpStatusCode.Created);

    private Task<int> EntregarAsync(PedidoResposta p, DateTimeOffset em) => _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(
        $"UPDATE pedido SET status = 'entregue', entregue_em = {em} WHERE id = {p.Id}"));

    private Task<int> SituacaoAsync(PedidoResposta p, string situacao) => _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync(
        $"UPDATE pedido SET status = {situacao}::status_pedido WHERE id = {p.Id}"));

    private void Passar(int dias) => _relogio.Agora = _relogio.Agora.AddDays(dias);

    private async Task<int> RodarAsync()
    {
        await using var escopo = _api.Services.CreateAsyncScope();
        return await escopo.ServiceProvider.GetRequiredService<ExclusaoDeFotos>().ApagarVencidasAsync(default);
    }

    private Task<Arquivo> RegistroAsync(Guid id) => _api.NoBancoAsync(b => b.Arquivos.AsNoTracking().SingleAsync(a => a.Id == id));

    private async Task<HttpStatusCode> BaixarAsync(string chave)
    {
        var link = await _api.Services.GetRequiredService<Armazenamento>().LinkAsync(chave);
        return (await Navegador.GetAsync(link.Url)).StatusCode;
    }

    [Fact]
    public async Task apaga_duas_versoes()
    {
        var foto = await FotoAsync();
        await EntregarAsync(await PedidoAsync(foto.Id), _relogio.Agora);
        var chave = (await RegistroAsync(foto.Id)).Chave;
        Assert.Equal(HttpStatusCode.OK, await BaixarAsync(Arquivo.ChaveDeImpressao(chave)));
        Passar(91);

        Assert.Equal(1, await RodarAsync());

        Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(chave));
        Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(Arquivo.ChaveDeImpressao(chave)));
        Assert.Equal(_relogio.Agora, (await RegistroAsync(foto.Id)).ExcluidoEm!.Value, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task auditoria_da_exclusao_so_leva_o_id()
    {
        var foto = await FotoAsync();
        Passar(91);

        await RodarAsync();

        var linha = await _api.NoBancoAsync(b => b.Auditorias.AsNoTracking().SingleAsync(a => a.Tabela == "arquivo"));
        Assert.Equal((foto.Id, AcaoAuditoria.Excluiu), (linha.RegistroId, linha.Acao));
        // Sem quem (foi a rotina) e sem conteúdo: nem nome ou chave do arquivo, nem dado pessoal.
        Assert.Null(linha.UsuarioId);
        Assert.Null(linha.Alteracoes);
    }

    [Fact]
    public async Task link_404_depois()
    {
        var foto = await FotoAsync();
        await EntregarAsync(await PedidoAsync(foto.Id), _relogio.Agora);
        Passar(91);

        await RodarAsync();

        Assert.Equal(HttpStatusCode.NotFound, (await _ana.GetAsync($"{Arquivos}/{foto.Id}/link")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Navegador.GetAsync(foto.Url)).StatusCode); // o link assinado antigo
    }

    [Fact]
    public async Task dentro_do_prazo_fica()
    {
        var foto = await FotoAsync();
        var p = await PedidoAsync(foto.Id);
        Passar(100);
        await EntregarAsync(p, _relogio.Agora.AddDays(-89));

        Assert.Equal(0, await RodarAsync());

        // Em andamento não vence nunca, por mais velho que seja; nem entregue sem data de entrega.
        foreach (var situacao in new[] { "enviado", "aguardando_sinal", "entregue" })
        {
            await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE pedido SET entregue_em = NULL WHERE id = {p.Id}"));
            await SituacaoAsync(p, situacao);
            Assert.Equal(0, await RodarAsync());
        }
        Assert.Null((await RegistroAsync(foto.Id)).ExcluidoEm);
    }

    [Fact]
    public async Task prazo_nulo_nao_apaga()
    {
        var foto = await FotoAsync();
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE papelaria SET dias_retencao_foto = NULL"));
        Passar(4000);

        Assert.Equal(0, await RodarAsync());
        Assert.Null((await RegistroAsync(foto.Id)).ExcluidoEm);
    }

    [Fact]
    public async Task foto_compartilhada()
    {
        var foto = await FotoAsync();
        var (um, dois) = (await PedidoAsync(foto.Id), await PedidoAsync(foto.Id));
        await EntregarAsync(um, _relogio.Agora);
        await EntregarAsync(dois, _relogio.Agora.AddDays(30));
        Passar(91);

        Assert.Equal(0, await RodarAsync());
        Passar(30);
        Assert.Equal(1, await RodarAsync());
    }

    [Fact]
    public async Task rascunho_e_cancelado()
    {
        var (doRascunho, doCancelado) = (await FotoAsync(), await FotoAsync());
        await PedidoAsync(doRascunho.Id);
        var cancelado = await PedidoAsync(doCancelado.Id);
        Passar(60);
        await LerAsync<PedidoResposta>(await _ana.PostAsJsonAsync($"{Rota}/{cancelado.Id}/cancelamento",
            new { motivo = "Desisti.", versao = cancelado.Versao }));
        Passar(31);

        // O rascunho mudou há 91 dias; o cancelamento, há 31.
        Assert.Equal(1, await RodarAsync());
        Assert.NotNull((await RegistroAsync(doRascunho.Id)).ExcluidoEm);
        Assert.Null((await RegistroAsync(doCancelado.Id)).ExcluidoEm);
        Passar(60);
        Assert.Equal(1, await RodarAsync());
    }

    [Fact]
    public async Task rascunho_em_edicao_nao_perde_a_foto()
    {
        var foto = await FotoAsync();
        var p = await PedidoAsync(foto.Id);
        Passar(91);
        // Gravar os itens não gera histórico: só o pedido mostra que o rascunho está em uso (RN108).
        await LerAsync<PedidoResposta>(await _ana.PutAsJsonAsync($"{Rota}/{p.Id}/itens",
            new ItensEntrada([new(_c.Modelo, 2, [_c.Azul], null, p.Itens[0].Id)], p.Versao)));

        Assert.Equal(0, await RodarAsync());
        Assert.Null((await RegistroAsync(foto.Id)).ExcluidoEm);
        Passar(91);
        Assert.Equal(1, await RodarAsync());
    }

    [Fact]
    public async Task orfa()
    {
        var velha = await FotoAsync();
        Passar(30);
        var nova = await FotoAsync();
        Passar(61);

        Assert.Equal(1, await RodarAsync());
        Assert.NotNull((await RegistroAsync(velha.Id)).ExcluidoEm);
        Assert.Null((await RegistroAsync(nova.Id)).ExcluidoEm);
    }

    [Fact]
    public async Task falha_reprocessa()
    {
        var foto = await FotoAsync();
        Passar(91);
        var errado = minio.Configuracao(300);
        using var armazenamento = new Armazenamento(Options.Create(new OpcoesArmazenamento
        {
            Endereco = minio.Endereco, Bucket = errado["Armazenamento:Bucket"]!, Usuario = "maunz", Senha = "senha_errada",
        }));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Fotos:SimularExclusao"] = "false" }).Build();

        await using (var escopo = _api.Services.CreateAsyncScope())
        {
            var rotina = new ExclusaoDeFotos(escopo.ServiceProvider.GetRequiredService<MaunzDbContext>(), armazenamento, _relogio, config,
                NullLogger<ExclusaoDeFotos>.Instance);
            Assert.Equal(0, await rotina.ApagarVencidasAsync(default));
            Assert.Equal(0, await rotina.ApagarVencidasAsync(default));
        }
        var falhou = await RegistroAsync(foto.Id);
        Assert.NotNull(falhou.ExcluidoEm);
        Assert.Equal(2, falhou.TentativasExclusao);
        Assert.NotEmpty(falhou.ErroExclusao!);
        Assert.Equal(HttpStatusCode.OK, await BaixarAsync(falhou.Chave));

        Assert.Equal(1, await RodarAsync());
        var apagada = await RegistroAsync(foto.Id);
        Assert.NotNull(apagada.ExcluidoEm);
        Assert.Null(apagada.ErroExclusao);
    }

    [Fact]
    public async Task idempotente()
    {
        var foto = await FotoAsync();
        Passar(91);
        Assert.Equal(1, await RodarAsync());
        var antes = await RegistroAsync(foto.Id);
        var auditoria = await _api.NoBancoAsync(b => b.Auditorias.CountAsync());
        Passar(1);

        Assert.Equal(0, await RodarAsync());

        Assert.Equal(antes.ExcluidoEm, (await RegistroAsync(foto.Id)).ExcluidoEm);
        Assert.Equal(auditoria, await _api.NoBancoAsync(b => b.Auditorias.CountAsync()));
    }

    [Fact]
    public async Task pedido_segue_legivel_sem_imagem()
    {
        var foto = await FotoAsync();
        var p = await PedidoAsync(foto.Id);
        Assert.Empty(p.Itens[0].FotosRemovidas);
        await EntregarAsync(p, _relogio.Agora);
        Passar(91);
        await RodarAsync();

        var lido = await LerAsync<PedidoResposta>(await _ana.GetAsync($"{Rota}/{p.Id}"));

        Assert.Equal("entregue", lido.Situacao);
        Assert.Equal(foto.Id, lido.Itens[0].Personalizacao.Fundos!.Frente!.ArquivoId);
        Assert.Equal([foto.Id], lido.Itens[0].FotosRemovidas);
        Assert.Equal(HttpStatusCode.NotFound, (await _ana.GetAsync($"{Arquivos}/{foto.Id}/link")).StatusCode);
    }

    [Fact]
    public async Task referencia_vence_como_a_foto()
    {
        var referencia = await FotoAsync("referencia");
        var chave = (await RegistroAsync(referencia.Id)).Chave;
        Assert.Equal(TipoArquivo.Referencia, (await RegistroAsync(referencia.Id)).Tipo);
        Passar(91);

        Assert.Equal(1, await RodarAsync());

        Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(chave));
        Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(Arquivo.ChaveDeImpressao(chave)));
    }

    /// <summary>Um pedido enviado e aceito, que já recebe solicitação.</summary>
    private async Task<PedidoResposta> FechadoAsync()
    {
        var p = await LerAsync<PedidoResposta>(await _ana.PostAsJsonAsync(Rota, new PedidoEntrada(Itens: [_c.Item()])), HttpStatusCode.Created);
        p = await LerAsync<PedidoResposta>(await _ana.PostAsJsonAsync($"{Rota}/{p.Id}/envio", new EnvioEntrada(true, p.Total, p.Versao)));
        return await LerAsync<PedidoResposta>(await _papeleiro.PostAsJsonAsync($"{Rota}/{p.Id}/aceite", new AceiteEntrada(10, p.Versao)));
    }

    private Task<HttpResponseMessage> SolicitarAsync(PedidoResposta p, Guid anexo) =>
        _ana.PostAsJsonAsync($"{Rota}/{p.Id}/solicitacoes", new SolicitacaoEntrada("Como na imagem.", p.Versao, [anexo]));

    [Fact]
    public async Task foto_em_solicitacao_compartilhada()
    {
        var foto = await FotoAsync("referencia");
        var (um, dois) = (await FechadoAsync(), await FechadoAsync());
        foreach (var p in new[] { um, dois })
            await LerAsync<SolicitacaoResposta>(await SolicitarAsync(p, foto.Id), HttpStatusCode.Created);
        await EntregarAsync(um, _relogio.Agora);
        Passar(91);

        Assert.Equal(0, await RodarAsync()); // o outro pedido está aberto
        await EntregarAsync(dois, _relogio.Agora.AddDays(-89));
        Assert.Equal(0, await RodarAsync());
        Passar(2);
        Assert.Equal(1, await RodarAsync());
    }

    [Fact]
    public async Task falha_no_banco_nao_para_a_rodada()
    {
        var (presa, livre) = (await FotoAsync(), await FotoAsync());
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync(GatilhoQueRecusa.Replace("PRESA", presa.Id.ToString())));
        Passar(91);

        Assert.Equal(1, await RodarAsync());

        var registro = await RegistroAsync(presa.Id);
        Assert.Null(registro.ExcluidoEm);
        Assert.Equal(HttpStatusCode.OK, await BaixarAsync(registro.Chave));
        Assert.NotNull((await RegistroAsync(livre.Id)).ExcluidoEm);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Auditorias.CountAsync(a => a.RegistroId == presa.Id)));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync("DROP TRIGGER recusar_exclusao ON arquivo"));
        Assert.Equal(1, await RodarAsync());
    }

    /// <summary>
    /// Faz o papel da rotina no meio da exclusão: trava a foto e a marca apagada numa transação aberta, dispara o pedido da API
    /// e só confirma quando ele estiver esperando a trava (ou já tiver respondido, se não travar nada).
    /// </summary>
    private async Task<HttpResponseMessage> DuranteExclusaoAsync(Guid foto, Func<Task<HttpResponseMessage>> pedir)
    {
        await using var escopo = _api.Services.CreateAsyncScope();
        var rotina = escopo.ServiceProvider.GetRequiredService<MaunzDbContext>();
        await using var transacao = await rotina.Database.BeginTransactionAsync();
        await rotina.Database.ExecuteSqlAsync($"UPDATE arquivo SET excluido_em = now() WHERE id = {foto}");
        var resposta = pedir();
        for (var i = 0; i < 200 && !resposta.IsCompleted; i++)
        {
            var esperando = await _api.NoBancoAsync(b => b.Database.SqlQuery<int>(
                $"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'").SingleAsync());
            if (esperando > 0) break;
            await Task.Delay(50);
        }
        await transacao.CommitAsync();
        return await resposta;
    }

    [Fact]
    public async Task foto_apagada_durante_a_ligacao_e_recusada()
    {
        var foto = await FotoAsync();

        var resposta = await DuranteExclusaoAsync(foto.Id, () => _ana.PostAsJsonAsync(Rota,
            new PedidoEntrada(Itens: [new(_c.Modelo, 1, [_c.Azul], new(null, new(Frente: new(foto.Id))))])));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.Pedidos.CountAsync()));
    }

    [Fact]
    public async Task foto_apagada_durante_o_anexo_e_recusada()
    {
        var foto = await FotoAsync("referencia");
        var p = await FechadoAsync();

        var resposta = await DuranteExclusaoAsync(foto.Id, () => SolicitarAsync(p, foto.Id));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Equal(0, await _api.NoBancoAsync(b => b.SolicitacaoArquivos.CountAsync()));
    }

    [Fact]
    public async Task rotina_pula_foto_que_esta_sendo_ligada()
    {
        var foto = await FotoAsync();
        Passar(91);
        await using (var escopo = _api.Services.CreateAsyncScope())
        {
            var pedido = escopo.ServiceProvider.GetRequiredService<MaunzDbContext>();
            await using var transacao = await pedido.Database.BeginTransactionAsync();
            Assert.True(await FotosDoPedido.SegurarAsync(pedido, [foto.Id], default));
            Assert.Equal(0, await RodarAsync());
        }
        Assert.Equal(1, await RodarAsync());
    }

    [Fact]
    public async Task simulacao_so_registra_e_e_o_padrao()
    {
        var foto = await FotoAsync();
        Passar(91);
        await using var escopo = _api.Services.CreateAsyncScope();
        var servicos = escopo.ServiceProvider;
        var rotina = new ExclusaoDeFotos(servicos.GetRequiredService<MaunzDbContext>(), servicos.GetRequiredService<Armazenamento>(), _relogio,
            new ConfigurationBuilder().Build(), NullLogger<ExclusaoDeFotos>.Instance);

        Assert.Equal(1, await rotina.ApagarVencidasAsync(default));

        var registro = await RegistroAsync(foto.Id);
        Assert.Null(registro.ExcluidoEm);
        Assert.Equal(HttpStatusCode.OK, await BaixarAsync(registro.Chave));
    }

    private const string GatilhoQueRecusa = """
        CREATE FUNCTION recusar_exclusao() RETURNS trigger LANGUAGE plpgsql AS $f$ BEGIN RAISE EXCEPTION 'falha de teste'; END $f$;
        CREATE TRIGGER recusar_exclusao BEFORE UPDATE ON arquivo FOR EACH ROW WHEN (OLD.id = 'PRESA') EXECUTE FUNCTION recusar_exclusao();
        """;

    // Por SQL, para compilar antes de a coluna existir.
    private Task<DateTimeOffset?> ObjetoApagadoEmAsync(Guid id) => _api.NoBancoAsync(b => b.Database.SqlQuery<DateTimeOffset?>(
        $"SELECT objeto_apagado_em AS \"Value\" FROM arquivo WHERE id = {id}").SingleAsync());

    private Task<int> AuditoriasAsync(Guid id) => _api.NoBancoAsync(b => b.Auditorias.CountAsync(a => a.RegistroId == id));

    /// <summary>Roda a rotina com um armazenamento que recusa tudo (senha errada).</summary>
    private async Task<int> RodarSemArmazenamentoAsync()
    {
        using var armazenamento = new Armazenamento(Options.Create(new OpcoesArmazenamento
        {
            Endereco = minio.Endereco, Bucket = minio.Configuracao(300)["Armazenamento:Bucket"]!, Usuario = "maunz", Senha = "senha_errada",
        }));
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Fotos:SimularExclusao"] = "false" }).Build();
        await using var escopo = _api.Services.CreateAsyncScope();
        return await new ExclusaoDeFotos(escopo.ServiceProvider.GetRequiredService<MaunzDbContext>(), armazenamento, _relogio, config,
            NullLogger<ExclusaoDeFotos>.Instance).ApagarVencidasAsync(default);
    }

    [Fact]
    public async Task falha_do_banco_apos_apagar_nao_deixa_foto_viva()
    {
        var foto = await FotoAsync();
        var chave = (await RegistroAsync(foto.Id)).Chave;
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlRawAsync(GatilhoQueRecusa.Replace("PRESA", foto.Id.ToString())));
        Passar(91);

        Assert.Equal(0, await RodarAsync());

        Assert.Null((await RegistroAsync(foto.Id)).ExcluidoEm);
        Assert.Equal(HttpStatusCode.OK, await BaixarAsync(chave));
        Assert.Equal(HttpStatusCode.OK, await BaixarAsync(Arquivo.ChaveDeImpressao(chave)));
    }

    [Fact]
    public async Task falha_do_armazenamento_deixa_pendente_e_repete()
    {
        var foto = await FotoAsync();
        var chave = (await RegistroAsync(foto.Id)).Chave;
        Passar(91);

        Assert.Equal(0, await RodarSemArmazenamentoAsync());

        var pendente = await RegistroAsync(foto.Id);
        Assert.NotNull(pendente.ExcluidoEm);
        Assert.Null(await ObjetoApagadoEmAsync(foto.Id));
        Assert.NotEmpty(pendente.ErroExclusao!);
        Assert.Equal(HttpStatusCode.NotFound, (await _ana.GetAsync($"{Arquivos}/{foto.Id}/link")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await BaixarAsync(chave));
        Assert.Equal(1, await AuditoriasAsync(foto.Id));

        Assert.Equal(1, await RodarAsync());

        Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(chave));
        Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(Arquivo.ChaveDeImpressao(chave)));
        Assert.NotNull(await ObjetoApagadoEmAsync(foto.Id));
        Assert.Null((await RegistroAsync(foto.Id)).ErroExclusao);
        Assert.Equal(1, await AuditoriasAsync(foto.Id));
    }

    [Fact]
    public async Task pendente_sem_erro_e_apagado_na_rodada_seguinte()
    {
        var foto = await FotoAsync();
        var chave = (await RegistroAsync(foto.Id)).Chave;
        // Queda entre os dois passos: o banco já diz apagada, e o objeto ficou.
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE arquivo SET excluido_em = now() WHERE id = {foto.Id}"));

        Assert.Equal(1, await RodarAsync());

        Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(chave));
        Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(Arquivo.ChaveDeImpressao(chave)));
        Assert.NotNull(await ObjetoApagadoEmAsync(foto.Id));
    }

    [Fact]
    public async Task pendente_sai_sem_prazo_e_na_simulacao()
    {
        Task<int> PendenteAsync(Guid id) => _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE arquivo SET excluido_em = now() WHERE id = {id}"));
        async Task SaiuAsync(Guid id)
        {
            var chave = (await RegistroAsync(id)).Chave;
            Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(chave));
            Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(Arquivo.ChaveDeImpressao(chave)));
            Assert.NotNull(await ObjetoApagadoEmAsync(id));
        }

        // Parte 1: sem prazo de retenção, a pendente sai mesmo assim (RN114).
        var a = await FotoAsync();
        await PendenteAsync(a.Id);
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE papelaria SET dias_retencao_foto = NULL"));
        Assert.Equal(1, await RodarAsync());
        await SaiuAsync(a.Id);

        // Parte 2: com a simulação ligada (o padrão), a pendente sai e a vencida fica.
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"UPDATE papelaria SET dias_retencao_foto = 90"));
        var (pendente, vencida) = (await FotoAsync(), await FotoAsync());
        await PendenteAsync(pendente.Id);
        Passar(91);
        await using var escopo = _api.Services.CreateAsyncScope();
        var servicos = escopo.ServiceProvider;
        var rotina = new ExclusaoDeFotos(servicos.GetRequiredService<MaunzDbContext>(), servicos.GetRequiredService<Armazenamento>(), _relogio,
            new ConfigurationBuilder().Build(), NullLogger<ExclusaoDeFotos>.Instance);

        Assert.Equal(2, await rotina.ApagarVencidasAsync(default));

        await SaiuAsync(pendente.Id);
        var fica = await RegistroAsync(vencida.Id);
        Assert.Null(fica.ExcluidoEm);
        Assert.Equal(HttpStatusCode.OK, await BaixarAsync(fica.Chave));
    }

    [Fact]
    public async Task migracao_objeto_apagado_preenche_e_reverte()
    {
        var (apagada, viva) = (await FotoAsync(), await FotoAsync());
        await using var escopo = _api.Services.CreateAsyncScope();
        var c = escopo.ServiceProvider.GetRequiredService<MaunzDbContext>();
        var migrador = c.GetService<IMigrator>();
        var todas = c.Database.GetMigrations().ToList();
        Assert.Contains(todas, m => m.EndsWith("_ObjetoApagado"));
        var anterior = todas.TakeWhile(m => !m.EndsWith("_ObjetoApagado")).Last();
        Task<int> Colunas() => c.Database.SqlQuery<int>(
            $"SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_name = 'arquivo' AND column_name = 'objeto_apagado_em'").SingleAsync();

        await migrador.MigrateAsync(anterior);
        Assert.Equal(0, await Colunas());
        await c.Database.ExecuteSqlAsync($"UPDATE arquivo SET excluido_em = now() WHERE id = {apagada.Id}");
        await migrador.MigrateAsync();

        Assert.Equal((await RegistroAsync(apagada.Id)).ExcluidoEm, await ObjetoApagadoEmAsync(apagada.Id));
        Assert.Null(await ObjetoApagadoEmAsync(viva.Id));

        await migrador.MigrateAsync(anterior);
        Assert.Equal(0, await Colunas());
    }

    [Fact]
    public async Task exclusao_diaria_roda_ao_subir()
    {
        var foto = await FotoAsync();
        var chave = (await RegistroAsync(foto.Id)).Chave;
        Passar(91);
        var config = minio.Configuracao(300);
        config["Fotos:SimularExclusao"] = "false";
        config["Avisos:Agendar"] = "true";

        await using var outra = new ApiFactory(_conexao, _relogio, config);
        _ = outra.Services; // sobe a API; ninguém chama a rotina

        for (var i = 0; i < 200 && (await RegistroAsync(foto.Id)).ExcluidoEm is null; i++) await Task.Delay(50);
        Assert.NotNull((await RegistroAsync(foto.Id)).ExcluidoEm);
        Assert.Equal(HttpStatusCode.NotFound, await BaixarAsync(chave));
    }

    [Fact]
    public async Task migracao_privacidade_aplica_e_reverte()
    {
        var opcoes = new DbContextOptionsBuilder<MaunzDbContext>().UseNpgsql(await banco.CriarBancoVazioAsync(), MaunzDbContext.MapearEnums).Options;
        await using var c = new MaunzDbContext(opcoes);
        var migrador = c.GetService<IMigrator>();
        Task<List<string>> Colunas() => c.Database.SqlQuery<string>(
            $"SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_name = 'arquivo' AND column_name LIKE '%exclusao'").ToListAsync();
        Task<short?> Prazo() => c.Papelarias.Select(p => p.DiasRetencaoFoto).SingleAsync();

        var anteriores = c.Database.GetMigrations().TakeWhile(m => !m.EndsWith("_Privacidade")).ToList();
        await migrador.MigrateAsync(anteriores[^1]);
        Assert.Empty(await Colunas());

        await migrador.MigrateAsync();
        Assert.Equal(["erro_exclusao", "tentativas_exclusao"], (await Colunas()).Order());
        Assert.Equal((short)90, await Prazo()); // a linha que já existia, vazia

        await migrador.MigrateAsync(anteriores[^1]);
        Assert.Empty(await Colunas());
    }
}
