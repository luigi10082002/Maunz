using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Modulos.Receber.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Maunz.Api.Infra.Banco;

public sealed partial class MaunzDbContext
{
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<PedidoVersao> PedidoVersoes => Set<PedidoVersao>();
    public DbSet<ItemVersao> Itens => Set<ItemVersao>();
    public DbSet<ItemOpcao> ItemOpcoes => Set<ItemOpcao>();
    public DbSet<ItemConsumo> ItemConsumos => Set<ItemConsumo>();
    public DbSet<Solicitacao> Solicitacoes => Set<Solicitacao>();
    public DbSet<Comentario> Comentarios => Set<Comentario>();
    public DbSet<HistoricoStatus> Historicos => Set<HistoricoStatus>();
    public DbSet<Notificacao> Notificacoes => Set<Notificacao>();
    public DbSet<ContaReceber> ContasReceber => Set<ContaReceber>();

    private static void MapearEnumsPedidos(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder o)
    {
        o.MapEnum<StatusPedido>("status_pedido");
        o.MapEnum<CanalPedido>("canal_pedido");
        o.MapEnum<TipoSolicitacao>("tipo_solicitacao");
        o.MapEnum<StatusSolicitacao>("status_solicitacao");
        o.MapEnum<TipoCobranca>("tipo_cobranca");
    }

    private static void Id<T>(EntityTypeBuilder<T> e) where T : class
    {
        e.HasKey("Id");
        e.Property<Guid>("Id").HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
    }

    private static void CriadoEm<T>(EntityTypeBuilder<T> e) where T : class =>
        e.Property<DateTimeOffset>("CriadoEm").HasColumnName("criado_em").HasDefaultValueSql("now()");

    private static void MapearPedidos(ModelBuilder m)
    {
        m.HasPostgresEnum<StatusPedido>("status_pedido");
        m.HasPostgresEnum<CanalPedido>("canal_pedido");
        m.HasPostgresEnum<TipoSolicitacao>("tipo_solicitacao");
        m.HasPostgresEnum<StatusSolicitacao>("status_solicitacao");
        m.HasPostgresEnum<TipoCobranca>("tipo_cobranca");

        m.Entity<Pedido>(e =>
        {
            e.ToTable("pedido", t =>
            {
                t.HasCheckConstraint("ck_pedido_versao", "versao > 0");
                t.HasCheckConstraint("ck_pedido_prioridade", $"prioridade BETWEEN 0 AND {Pedido.PrioridadeMaxima}");
            });
            MapearRastroSemExclusao(e);
            e.Property(x => x.Numero).HasColumnName("numero").UseIdentityAlwaysColumn();
            e.HasIndex(x => x.Numero).IsUnique();
            e.Property(x => x.ClienteId).HasColumnName("cliente_id");
            e.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Canal).HasColumnName("canal").HasDefaultValue(CanalPedido.Site);
            // A chave estrangeira (versao_vigente_id, id) fecha um ciclo com pedido_versao: é criada na migração.
            e.Property(x => x.VersaoVigenteId).HasColumnName("versao_vigente_id");
            e.Property(x => x.Status).HasColumnName("status").HasDefaultValue(StatusPedido.Rascunho);
            e.Property(x => x.EntregaPrevista).HasColumnName("entrega_prevista");
            e.Property(x => x.FechadoEm).HasColumnName("fechado_em");
            e.Property(x => x.EntregueEm).HasColumnName("entregue_em");
            e.Property(x => x.TermosAceitosEm).HasColumnName("termos_aceitos_em");
            e.Property(x => x.TermosVersao).HasColumnName("termos_versao");
            e.HasIndex(x => new { x.ClienteId, x.CriadoEm }).IsDescending(false, true).HasDatabaseName("pedido_cliente");
            e.HasIndex(x => new { x.Status, x.AtualizadoEm }).HasDatabaseName("pedido_status");
            e.Property(x => x.Prioridade).HasColumnName("prioridade").HasDefaultValue((short)0);
            e.HasIndex(x => new { x.Status, x.Prioridade, x.EntregaPrevista }).IsDescending(false, true, false)
                .HasFilter("status IN ('sinal_pago', 'em_producao', 'pronto')").HasDatabaseName("pedido_fila");
        });

        m.Entity<PedidoVersao>(e =>
        {
            e.ToTable("pedido_versao", t =>
            {
                t.HasCheckConstraint("ck_pedido_versao_numero", "numero > 0");
                t.HasCheckConstraint("ck_pedido_versao_total", "total >= 0");
                t.HasCheckConstraint("ck_pedido_versao_percentual_sinal", "percentual_sinal BETWEEN 0 AND 100");
                t.HasCheckConstraint("ck_pedido_versao_prazo_producao_dias", "prazo_producao_dias > 0");
            });
            Id(e);
            CriadoEm(e);
            e.Property(x => x.PedidoId).HasColumnName("pedido_id");
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Numero).HasColumnName("numero");
            e.Property(x => x.CriadoPor).HasColumnName("criado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPor).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Ajuste).HasColumnName("ajuste").HasColumnType("numeric(12,2)").HasDefaultValue(0m);
            e.Property(x => x.Total).HasColumnName("total").HasColumnType("numeric(12,2)");
            e.Property(x => x.PercentualSinal).HasColumnName("percentual_sinal").HasColumnType("numeric(5,2)");
            e.Property(x => x.PrazoProducaoDias).HasColumnName("prazo_producao_dias");
            e.Property(x => x.AceitoClienteEm).HasColumnName("aceito_cliente_em");
            e.Property(x => x.AceitoPapeleiroEm).HasColumnName("aceito_papeleiro_em");
            e.HasIndex(x => new { x.PedidoId, x.Numero }).IsUnique();
            e.HasAlternateKey(x => new { x.Id, x.PedidoId });
            e.HasMany(x => x.Itens).WithOne().HasForeignKey(x => x.VersaoId).HasPrincipalKey(x => x.Id).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Itens).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        m.Entity<ItemVersao>(e =>
        {
            e.ToTable("item_versao", t =>
            {
                t.HasCheckConstraint("ck_item_versao_quantidade", "quantidade > 0");
                t.HasCheckConstraint("ck_item_versao_grossura_mm", "grossura_mm > 0");
                t.HasCheckConstraint("ck_item_versao_corte_elastico_mm", "corte_elastico_mm > 0");
                t.HasCheckConstraint("ck_item_versao_preco_unitario", "preco_unitario >= 0");
            });
            Id(e);
            e.Property(x => x.VersaoId).HasColumnName("versao_id");
            e.Property(x => x.ModeloId).HasColumnName("modelo_id");
            e.HasOne<Modelo>().WithMany().HasForeignKey(x => x.ModeloId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Sequencia).HasColumnName("sequencia");
            e.Property(x => x.Quantidade).HasColumnName("quantidade").HasDefaultValue((short)1);
            e.Property(x => x.ModeloCopia).HasColumnName("modelo_copia").HasColumnType("jsonb");
            e.Property(x => x.Personalizacao).HasColumnName("personalizacao").HasColumnType("jsonb").HasDefaultValueSql("'{}'::jsonb");
            e.Property(x => x.GrossuraMm).HasColumnName("grossura_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.CorteElasticoMm).HasColumnName("corte_elastico_mm").HasColumnType("numeric(6,1)");
            e.Property(x => x.PrecoUnitario).HasColumnName("preco_unitario").HasColumnType("numeric(12,2)");
            e.HasIndex(x => new { x.VersaoId, x.Sequencia }).IsUnique();
            e.HasMany(x => x.Opcoes).WithOne().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Opcoes).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.HasMany(x => x.Arquivos).WithOne().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Arquivos).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        m.Entity<ItemOpcao>(e =>
        {
            e.ToTable("item_opcao", t =>
            {
                t.HasCheckConstraint("ck_item_opcao_parte_codigo", "trim(parte_codigo) <> ''");
                t.HasCheckConstraint("ck_item_opcao_nome_opcao", "trim(nome_opcao) <> ''");
            });
            e.HasKey(x => new { x.ItemId, x.ParteCodigo });
            e.Property(x => x.ItemId).HasColumnName("item_id");
            e.Property(x => x.ParteCodigo).HasColumnName("parte_codigo").HasMaxLength(30);
            e.Property(x => x.OpcaoId).HasColumnName("opcao_id");
            e.HasOne<Opcao>().WithMany().HasForeignKey(x => x.OpcaoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.NomeOpcao).HasColumnName("nome_opcao").HasMaxLength(80);
            e.Property(x => x.Acrescimo).HasColumnName("acrescimo").HasColumnType("numeric(12,2)").HasDefaultValue(0m);
            e.Property(x => x.Valor).HasColumnName("valor").HasColumnType("jsonb");
        });

        m.Entity<ItemConsumo>(e =>
        {
            e.ToTable("item_consumo", t =>
            {
                t.HasCheckConstraint("ck_item_consumo_quantidade", "quantidade > 0");
                t.HasCheckConstraint("ck_item_consumo_custo_unitario", "custo_unitario >= 0");
            });
            e.HasKey(x => new { x.ItemId, x.InsumoId });
            e.Property(x => x.ItemId).HasColumnName("item_id");
            e.HasOne<ItemVersao>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.InsumoId).HasColumnName("insumo_id");
            e.HasOne<Insumo>().WithMany().HasForeignKey(x => x.InsumoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Quantidade).HasColumnName("quantidade").HasColumnType("numeric(12,3)");
            e.Property(x => x.CustoUnitario).HasColumnName("custo_unitario").HasColumnType("numeric(12,4)");
        });

        m.Entity<Solicitacao>(e =>
        {
            e.ToTable("solicitacao", t =>
            {
                t.HasCheckConstraint("ck_solicitacao_negada_resposta", "status <> 'negada' OR resposta IS NOT NULL");
                t.HasCheckConstraint("ck_solicitacao_descricao", "trim(descricao) <> ''");
                t.HasCheckConstraint("ck_solicitacao_resposta", "trim(resposta) <> ''");
            });
            Id(e);
            CriadoEm(e);
            e.Property(x => x.PedidoId).HasColumnName("pedido_id");
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.VersaoBaseId).HasColumnName("versao_base_id");
            e.HasOne<PedidoVersao>().WithMany().HasForeignKey(x => x.VersaoBaseId).HasPrincipalKey(x => x.Id).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.VersaoPropostaId).HasColumnName("versao_proposta_id");
            e.HasOne<PedidoVersao>().WithMany().HasForeignKey(x => x.VersaoPropostaId).HasPrincipalKey(x => x.Id).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Tipo).HasColumnName("tipo");
            e.Property(x => x.Status).HasColumnName("status").HasDefaultValue(StatusSolicitacao.Pendente);
            e.Property(x => x.Descricao).HasColumnName("descricao");
            e.Property(x => x.NovaEntrega).HasColumnName("nova_entrega");
            e.Property(x => x.Itens).HasColumnName("itens").HasColumnType("jsonb");
            e.Property(x => x.Resposta).HasColumnName("resposta");
            e.Property(x => x.RespondidoPor).HasColumnName("respondido_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.RespondidoPor);
            e.Property(x => x.RespondidoEm).HasColumnName("respondido_em");
            // Índice único parcial (uma solicitação aberta por pedido) criado na migração.
        });

        m.Entity<Comentario>(e =>
        {
            e.ToTable("comentario", t => t.HasCheckConstraint("ck_comentario_texto", "trim(texto) <> ''"));
            Id(e);
            CriadoEm(e);
            e.Property(x => x.PedidoId).HasColumnName("pedido_id");
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.AutorId).HasColumnName("autor_id");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.AutorId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Texto).HasColumnName("texto");
            e.HasIndex(x => new { x.PedidoId, x.CriadoEm }).HasDatabaseName("comentario_pedido");
        });

        m.Entity<HistoricoStatus>(e =>
        {
            e.ToTable("historico_status", t => t.HasCheckConstraint("ck_historico_status_observacao", "trim(observacao) <> ''"));
            Id(e);
            CriadoEm(e);
            e.Property(x => x.PedidoId).HasColumnName("pedido_id");
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.De).HasColumnName("de");
            e.Property(x => x.Para).HasColumnName("para");
            e.Property(x => x.UsuarioId).HasColumnName("usuario_id");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId);
            e.Property(x => x.Observacao).HasColumnName("observacao");
            e.HasIndex(x => new { x.PedidoId, x.CriadoEm }).HasDatabaseName("historico_pedido");
            // O gatilho que só deixa incluir é criado na migração.
        });

        m.Entity<Notificacao>(e =>
        {
            e.ToTable("notificacao", t =>
            {
                t.HasCheckConstraint("ck_notificacao_tipo", "trim(tipo) <> ''");
                t.HasCheckConstraint("ck_notificacao_tentativas", "tentativas >= 0");
            });
            Id(e);
            CriadoEm(e);
            e.Property(x => x.UsuarioId).HasColumnName("usuario_id");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.PedidoId).HasColumnName("pedido_id");
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(40);
            e.Property(x => x.Tentativas).HasColumnName("tentativas").HasDefaultValue((short)0);
            e.Property(x => x.UltimoErro).HasColumnName("ultimo_erro");
            e.Property(x => x.ProximaTentativaEm).HasColumnName("proxima_tentativa_em").HasDefaultValueSql("now()");
            e.Property(x => x.EnviadoEm).HasColumnName("enviado_em");
            e.HasIndex(x => x.ProximaTentativaEm).HasFilter("enviado_em IS NULL").HasDatabaseName("notificacao_fila");
        });

        m.Entity<ContaReceber>(e =>
        {
            e.ToTable("conta_receber", t =>
            {
                t.HasCheckConstraint("ck_conta_receber_versao", "versao > 0");
                t.HasCheckConstraint("ck_conta_receber_valor", "valor > 0");
            });
            MapearRastroSemExclusao(e);
            e.Property(x => x.PedidoId).HasColumnName("pedido_id");
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Tipo).HasColumnName("tipo");
            e.Property(x => x.Valor).HasColumnName("valor").HasColumnType("numeric(12,2)");
            e.Property(x => x.Vencimento).HasColumnName("vencimento");
            e.Property(x => x.CanceladaEm).HasColumnName("cancelada_em");
            e.HasIndex(x => new { x.PedidoId, x.Tipo }).IsUnique().HasFilter("cancelada_em IS NULL").HasDatabaseName("conta_receber_tipo_unica");
            e.HasIndex(x => x.Vencimento).HasFilter("cancelada_em IS NULL").HasDatabaseName("conta_receber_vencimento");
            // Os recebimentos de um pedido passam pelas cobranças dele, inclusive as canceladas: o índice único acima é parcial.
            e.HasIndex(x => x.PedidoId, "conta_receber_pedido");
        });
    }
}
