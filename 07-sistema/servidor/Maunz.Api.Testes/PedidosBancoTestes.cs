using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Testes.Apoio;
using Maunz.Api.Modulos.Receber.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;

namespace Maunz.Api.Testes;

/// <summary>Restrições das tabelas do pedido (S4 P1), conferidas no PostgreSQL real.</summary>
[Collection(BancoColecao.Nome)]
public sealed class PedidosBancoTestes(BancoFixture banco)
{
    private const string ViolaCheck = PostgresErrorCodes.CheckViolation;
    private const string ViolaUnico = PostgresErrorCodes.UniqueViolation;
    private const string ViolaFk = PostgresErrorCodes.ForeignKeyViolation;
    private const string Recusado = PostgresErrorCodes.RaiseException;

    private static readonly DateTimeOffset Agora = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    private sealed record Base(Guid Usuario, Guid Cliente, Guid Modelo, Guid Parte, Guid Opcao, Guid Insumo, Guid Pedido, Guid Versao, Guid Item);

    /// <summary>Um pedido em rascunho com uma versão e um item (com elástico), gravados pelo EF.</summary>
    private static async Task<Base> SemearAsync(MaunzDbContext c)
    {
        var usuario = new Usuario(Guid.NewGuid(), "Ana", "ana@exemplo.com", Agora);
        var cliente = new Cliente("Ana", "ana@exemplo.com", null, null, null, null, Agora);
        var papel = new Papel(Guid.NewGuid(), "Sulfite 90 g", 90, 0.11m);
        var medidas = new MedidasModelo(145m, 215m, 140m, 210m, 96, 1.9m, 16, 8m, 2.5m, 20m, 3m, 190m, 10m);
        var modelo = new Modelo(papel.Id, "A5", null, "caderno", "wire-o", medidas, 49.9m, 7, null, Agora);
        var parte = new Parte(Guid.NewGuid(), modelo.Id, "elastico", "Elástico", PermissaoParte.Lista, false, 1);
        var opcao = new Opcao(Guid.NewGuid(), parte.Id, "Azul escuro", "{}", 6m, true, true, 1);
        var insumo = new Insumo("Elástico", UnidadeMedida.M, 1m, 0m, null, Agora);
        c.AddRange(usuario, cliente, papel, modelo, parte, opcao, insumo);
        await c.SaveChangesAsync();

        var pedido = new Pedido(cliente.Id, CanalPedido.Site, usuario.Id, Agora);
        c.AddRange(pedido, pedido.HistoricoDaCriacao());
        await c.SaveChangesAsync();
        var item = MontagemItem.Montar(new(modelo, papel, [parte], [opcao], [], [], [],
            [new FichaTecnicaItem(Guid.NewGuid(), Guid.NewGuid(), insumo.Id, OrigemConsumo.Opcao, opcao.Id, TipoConsumo.Formula, null, "corte_elastico")]), 1, 1, [opcao.Id]).Item!;
        var versao = PedidoVersao.Montar(pedido.Id, 1, usuario.Id, 0m, [item], Agora)!;
        c.Add(versao);
        await c.SaveChangesAsync();
        return new(usuario.Id, cliente.Id, modelo.Id, parte.Id, opcao.Id, insumo.Id, pedido.Id, versao.Id, item.Id);
    }

    private async Task<(MaunzDbContext, Base)> ContextoAsync()
    {
        var c = new MaunzDbContext(new DbContextOptionsBuilder<MaunzDbContext>().UseNpgsql(await banco.CriarBancoAsync(), MaunzDbContext.MapearEnums).Options);
        await c.MigrarAsync();
        return (c, await SemearAsync(c));
    }

    private static Task<int> Sql(MaunzDbContext c, FormattableString comando) => c.Database.ExecuteSqlAsync(comando);

    private static async Task Recusa(string codigo, Task tarefa, string? restricao = null)
    {
        var erro = await Assert.ThrowsAsync<PostgresException>(() => tarefa);
        Assert.Equal(codigo, erro.SqlState);
        if (restricao is not null) Assert.Equal(restricao, erro.ConstraintName);
    }

    [Fact]
    public async Task Pedido_volta_do_banco_com_numero_copia_e_opcoes()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        c.ChangeTracker.Clear();

        var pedido = await c.Pedidos.AsNoTracking().SingleAsync();
        var versao = await c.PedidoVersoes.AsNoTracking().Include(v => v.Itens).ThenInclude(i => i.Opcoes).SingleAsync();

        Assert.Equal((1, StatusPedido.Rascunho, CanalPedido.Site), (pedido.Numero, pedido.Status, pedido.Canal));
        var item = Assert.Single(versao.Itens);
        Assert.Equal((55.9m, 55.9m, 273.7m), (versao.Total, item.PrecoUnitario, item.CorteElasticoMm));
        Assert.Contains("\"precoBase\": 49.9", item.ModeloCopia);
        Assert.Equal(("elastico", "Azul escuro", b.Opcao), (item.Opcoes[0].ParteCodigo, item.Opcoes[0].NomeOpcao, item.Opcoes[0].OpcaoId));
    }

    [Fact]
    public async Task Versao_vigente_tem_de_ser_do_proprio_pedido()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        var outro = Guid.NewGuid();
        await Sql(c, $"INSERT INTO pedido (id, cliente_id) VALUES ({outro}, {b.Cliente})");

        Assert.Equal(1, await Sql(c, $"UPDATE pedido SET versao_vigente_id = {b.Versao} WHERE id = {b.Pedido}"));
        await Recusa(ViolaFk, Sql(c, $"UPDATE pedido SET versao_vigente_id = {b.Versao} WHERE id = {outro}"), "pedido_versao_vigente_fk");
        await Recusa(ViolaCheck, Sql(c, $"UPDATE pedido SET versao = 0 WHERE id = {outro}"), "ck_pedido_versao");
        await Recusa("428C9" /* generated_always */, Sql(c, $"INSERT INTO pedido (cliente_id, numero) VALUES ({b.Cliente}, 99)"));
    }

    [Fact]
    public async Task Versao_e_item_recusam_valores_fora_dos_limites()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        Task<int> Versao(int numero, decimal total) =>
            Sql(c, $"INSERT INTO pedido_versao (pedido_id, numero, criado_por, total) VALUES ({b.Pedido}, {numero}, {b.Usuario}, {total})");
        Task<int> Item(int seq, int quantidade = 1, decimal grossura = 10m, decimal? corte = null, decimal preco = 0m) => Sql(c,
            $"INSERT INTO item_versao (versao_id, modelo_id, sequencia, quantidade, modelo_copia, grossura_mm, corte_elastico_mm, preco_unitario) VALUES ({b.Versao}, {b.Modelo}, {seq}, {quantidade}, '{{}}'::jsonb, {grossura}, {corte}, {preco})");

        await Versao(2, 0m);
        await Recusa(ViolaUnico, Versao(2, 0m));
        await Recusa(ViolaCheck, Versao(0, 0m), "ck_pedido_versao_numero");
        await Recusa(ViolaCheck, Versao(3, -0.01m), "ck_pedido_versao_total");
        await Item(2);
        await Recusa(ViolaUnico, Item(2));
        await Recusa(ViolaCheck, Item(3, quantidade: 0), "ck_item_versao_quantidade");
        await Recusa(ViolaCheck, Item(3, grossura: 0m), "ck_item_versao_grossura_mm");
        await Recusa(ViolaCheck, Item(3, corte: 0m), "ck_item_versao_corte_elastico_mm");
        await Recusa(ViolaCheck, Item(3, preco: -0.01m), "ck_item_versao_preco_unitario");
    }

    [Fact]
    public async Task Opcao_e_consumo_do_item()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        Task<int> Opcao(string codigo, string nome) =>
            Sql(c, $"INSERT INTO item_opcao (item_id, parte_codigo, opcao_id, nome_opcao) VALUES ({b.Item}, {codigo}, {b.Opcao}, {nome})");
        Task<int> Consumo(decimal quantidade, decimal custo) =>
            Sql(c, $"INSERT INTO item_consumo (item_id, insumo_id, quantidade, custo_unitario) VALUES ({b.Item}, {b.Insumo}, {quantidade}, {custo})");

        await Opcao("tag", "Tag");
        await Recusa(ViolaUnico, Opcao("tag", "Outra"));
        await Recusa(ViolaCheck, Opcao(" ", "Tag"), "ck_item_opcao_parte_codigo");
        await Recusa(ViolaCheck, Opcao("letra", " "), "ck_item_opcao_nome_opcao");
        await Recusa(ViolaCheck, Consumo(0m, 1m), "ck_item_consumo_quantidade");
        await Recusa(ViolaCheck, Consumo(1m, -1m), "ck_item_consumo_custo_unitario");
        await Consumo(1m, 0m);
        await Recusa(ViolaUnico, Consumo(2m, 1m));
        await Recusa(ViolaFk, Sql(c, $"DELETE FROM opcao WHERE id = {b.Opcao}"));
    }

    [Fact]
    public async Task Solicitacao_so_uma_aberta_e_negada_exige_resposta()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        Task<int> Nova(string status, string? resposta = null, string? descricao = null) => Sql(c,
            $"INSERT INTO solicitacao (pedido_id, versao_base_id, tipo, status, resposta, descricao) VALUES ({b.Pedido}, {b.Versao}, 'alteracao', {status}::status_solicitacao, {resposta}, {descricao})");

        c.Add(new Solicitacao(b.Pedido, b.Versao, TipoSolicitacao.Cancelamento, null, Agora));
        await c.SaveChangesAsync();
        await Recusa(ViolaUnico, Nova("aguardando_cliente"), "solicitacao_aberta_unica");
        await Nova("negada", "Já comprei o material.");
        await Recusa(ViolaCheck, Nova("negada"), "ck_solicitacao_negada_resposta");
        await Recusa(ViolaCheck, Nova("aceita", " "), "ck_solicitacao_resposta");
        await Recusa(ViolaCheck, Nova("aceita", descricao: " "), "ck_solicitacao_descricao");
    }

    [Fact]
    public async Task Comentario_e_notificacao()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        c.AddRange(new Comentario(b.Pedido, b.Usuario, "Oi", Agora), new Notificacao(b.Usuario, b.Pedido, "pedido_enviado", Agora));
        await c.SaveChangesAsync();

        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO comentario (pedido_id, autor_id, texto) VALUES ({b.Pedido}, {b.Usuario}, ' ')"), "ck_comentario_texto");
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO notificacao (usuario_id, tipo) VALUES ({b.Usuario}, ' ')"), "ck_notificacao_tipo");
        await Recusa(ViolaCheck, Sql(c, $"UPDATE notificacao SET tentativas = -1"), "ck_notificacao_tentativas");
    }

    [Fact]
    public async Task Checks_aceitam_os_valores_no_limite()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        FormattableString[] aceitos =
        [
            $"UPDATE pedido SET versao = 1",
            $"INSERT INTO pedido_versao (pedido_id, numero, criado_por, total) VALUES ({b.Pedido}, 2, {b.Usuario}, 0)",
            $"INSERT INTO item_versao (versao_id, modelo_id, sequencia, quantidade, modelo_copia, grossura_mm, corte_elastico_mm, preco_unitario) VALUES ({b.Versao}, {b.Modelo}, 2, 1, '{{}}'::jsonb, 0.01, 0.1, 0)",
            $"INSERT INTO item_versao (versao_id, modelo_id, sequencia, modelo_copia, grossura_mm, corte_elastico_mm, preco_unitario) VALUES ({b.Versao}, {b.Modelo}, 3, '{{}}'::jsonb, 1, NULL, 0)",
            $"INSERT INTO item_opcao (item_id, parte_codigo, opcao_id, nome_opcao) VALUES ({b.Item}, 'a', {b.Opcao}, 'A')",
            $"INSERT INTO item_consumo (item_id, insumo_id, quantidade, custo_unitario) VALUES ({b.Item}, {b.Insumo}, 0.001, 0)",
            $"INSERT INTO solicitacao (pedido_id, versao_base_id, tipo, status, resposta, descricao) VALUES ({b.Pedido}, {b.Versao}, 'alteracao', 'negada', 'N', 'D')",
            $"INSERT INTO solicitacao (pedido_id, versao_base_id, tipo) VALUES ({b.Pedido}, {b.Versao}, 'alteracao')",
            $"INSERT INTO comentario (pedido_id, autor_id, texto) VALUES ({b.Pedido}, {b.Usuario}, 'a')",
            $"INSERT INTO historico_status (pedido_id, de, para, observacao) VALUES ({b.Pedido}, 'rascunho', 'enviado', 'a')",
            $"INSERT INTO historico_status (pedido_id, de, para) VALUES ({b.Pedido}, 'enviado', 'rascunho')",
            $"INSERT INTO notificacao (usuario_id, tipo, tentativas) VALUES ({b.Usuario}, 't', 0)",
            $"INSERT INTO conta_receber (pedido_id, tipo, valor) VALUES ({b.Pedido}, 'sinal', 0.01)",
            $"INSERT INTO conta_receber (pedido_id, tipo, valor, vencimento) VALUES ({b.Pedido}, 'saldo', 0.01, '2027-01-01')",
            $"UPDATE conta_receber SET versao = 1",
        ];

        foreach (var comando in aceitos)
            Assert.True(await Sql(c, comando) > 0, comando.Format);
    }

    [Fact]
    public async Task Numero_do_pedido_nao_se_repete()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;

        await Recusa(ViolaUnico, Sql(c, $"INSERT INTO pedido (cliente_id, numero) OVERRIDING SYSTEM VALUE VALUES ({b.Cliente}, 1)"), "IX_pedido_numero");
    }

    // CA50
    [Fact]
    public async Task Migracao_dos_pedidos_reverte_ate_a_inicial_e_reaplica()
    {
        var (c, _) = await ContextoAsync();
        await using var __ = c;
        var migrador = c.GetService<IMigrator>();
        async Task<(int, int, int)> Contar() => (
            await c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public' AND table_name IN ('pedido','pedido_versao','item_versao','item_opcao','item_consumo','solicitacao','comentario','historico_status','notificacao','conta_receber')").SingleAsync(),
            await c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_type WHERE typname IN ('status_pedido','canal_pedido','tipo_solicitacao','status_solicitacao','tipo_cobranca')").SingleAsync(),
            await c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_proc WHERE proname = 'historico_somente_insercao'").SingleAsync());
        Task<int> ColunasNovas() => c.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_schema = 'public' AND (table_name, column_name) IN (('pedido_versao','prazo_producao_dias'), ('pedido_versao','percentual_sinal'), ('papelaria','fuso'))").SingleAsync();
        Assert.Equal((10, 5, 1), await Contar());
        Assert.Equal(3, await ColunasNovas());

        await migrador.MigrateAsync("20261220161333_Inicial"); // com um pedido gravado
        Assert.Equal((0, 0, 0), await Contar());
        Assert.Equal(0, await ColunasNovas());

        await migrador.MigrateAsync();
        Assert.Equal((10, 5, 1), await Contar());
        Assert.Equal(3, await ColunasNovas());
    }

    // CA83
    [Fact]
    public async Task Historico_so_aceita_inclusao_e_mudanca_recusada_nao_grava()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        var pedido = await c.Pedidos.SingleAsync();

        var (historico, _) = pedido.MudarSituacao(StatusPedido.Entregue, QuemMuda.Papeleiro, new(SaldoPago: true), b.Usuario, Agora);
        await c.SaveChangesAsync();

        Assert.Null(historico);
        Assert.Equal(1, await c.Historicos.CountAsync());
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO historico_status (pedido_id, para, observacao) VALUES ({b.Pedido}, 'enviado', ' ')"), "ck_historico_status_observacao");
        await Recusa(Recusado, Sql(c, $"UPDATE historico_status SET observacao = 'x'"));
        await Recusa(Recusado, Sql(c, $"DELETE FROM historico_status"));
        await Recusa(Recusado, Sql(c, $"TRUNCATE historico_status"));
    }

    [Fact]
    public async Task Rascunho_nunca_enviado_pode_ser_apagado_e_enviado_nao()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        var enviado = Guid.NewGuid();
        await Sql(c, $"INSERT INTO pedido (id, cliente_id) VALUES ({enviado}, {b.Cliente})");
        await Sql(c, $"INSERT INTO historico_status (pedido_id, para) VALUES ({enviado}, 'rascunho')");
        await Sql(c, $"INSERT INTO historico_status (pedido_id, de, para) VALUES ({enviado}, 'rascunho', 'enviado')");

        await Recusa(Recusado, Sql(c, $"DELETE FROM pedido WHERE id = {enviado}"));
        Assert.Equal(1, await Sql(c, $"DELETE FROM pedido WHERE id = {b.Pedido}"));
        Assert.Equal(0, await c.Itens.CountAsync());
        Assert.Equal(2, await c.Historicos.CountAsync());
    }

    [Fact]
    public async Task Cobranca_uma_ativa_por_tipo_e_saldo_pode_nascer_sem_vencimento()
    {
        var (c, b) = await ContextoAsync();
        await using var _ = c;
        Task<int> Nova(string tipo, decimal valor, DateOnly? vencimento = null) =>
            Sql(c, $"INSERT INTO conta_receber (pedido_id, tipo, valor, vencimento) VALUES ({b.Pedido}, {tipo}::tipo_cobranca, {valor}, {vencimento})");

        c.Add(new ContaReceber(b.Pedido, TipoCobranca.Sinal, 20m, null, b.Usuario, Agora));
        await c.SaveChangesAsync();
        await Recusa(ViolaUnico, Nova("sinal", 10m), "conta_receber_tipo_unica");
        await Sql(c, $"UPDATE conta_receber SET cancelada_em = now()");
        await Nova("sinal", 10m);
        await Recusa(ViolaCheck, Nova("saldo", 0m, new DateOnly(2027, 1, 1)), "ck_conta_receber_valor");
        await Nova("saldo", 10m); // o vencimento vem quando o sinal é pago
        await Recusa(ViolaCheck, Sql(c, $"UPDATE conta_receber SET versao = 0"), "ck_conta_receber_versao");
        await Recusa(ViolaFk, Sql(c, $"DELETE FROM pedido WHERE id = {b.Pedido}"));
    }

    [Fact]
    public async Task Opcao_usada_num_pedido_e_desativada_e_o_pedido_entra_na_auditoria()
    {
        await using var api = new ApiFactory(await banco.CriarBancoAsync());
        var papeleiro = api.ClienteCom(GeradorDeToken.Gerar(Guid.NewGuid(), "Paula", "paula@exemplo.com", "papeleiro"));
        var b = await api.NoBancoAsync(SemearAsync);
        var rota = $"/api/v1/modelos/{b.Modelo}/partes";
        Assert.True(await api.NoBancoAsync(c => c.Auditorias.AnyAsync(a => a.Tabela == "pedido" && a.RegistroId == b.Pedido)));

        var semParte = await papeleiro.PutAsJsonAsync(rota, new PartesEntrada([], 1));
        var semOpcao = await papeleiro.PutAsJsonAsync(rota, new PartesEntrada([new ParteEntrada(b.Parte, "elastico", "Elástico", "fixa", false, [], null)], 1));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, semParte.StatusCode);
        Assert.Equal(HttpStatusCode.OK, semOpcao.StatusCode);
        Assert.False(await api.NoBancoAsync(c => c.Opcoes.Where(o => o.Id == b.Opcao).Select(o => o.Ativo).SingleAsync()));
    }
}
