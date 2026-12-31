using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Estoque.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Infra.Banco;

public sealed partial class MaunzDbContext
{
    public DbSet<Compra> Compras => Set<Compra>();
    public DbSet<CompraItem> CompraItens => Set<CompraItem>();
    public DbSet<CompraItemPedido> CompraItemPedidos => Set<CompraItemPedido>();
    public DbSet<CompraRecebimento> CompraRecebimentos => Set<CompraRecebimento>();
    public DbSet<MovimentoEstoque> MovimentosEstoque => Set<MovimentoEstoque>();

    private static void MapearEnumsCompras(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder o)
    {
        o.MapEnum<StatusCompra>("status_compra");
        o.MapEnum<TipoMovimento>("tipo_movimento");
    }

    private static void MapearCompras(ModelBuilder m)
    {
        m.HasPostgresEnum<StatusCompra>("status_compra");
        m.HasPostgresEnum<TipoMovimento>("tipo_movimento");

        m.Entity<Compra>(e =>
        {
            e.ToTable("compra", t => t.HasCheckConstraint("ck_compra_versao", "versao > 0"));
            MapearRastroSemExclusao(e);
            e.Property(x => x.Numero).HasColumnName("numero").UseIdentityAlwaysColumn();
            e.HasIndex(x => x.Numero).IsUnique();
            e.Property(x => x.FornecedorId).HasColumnName("fornecedor_id");
            e.HasOne<Fornecedor>().WithMany().HasForeignKey(x => x.FornecedorId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Status).HasColumnName("status").HasDefaultValue(StatusCompra.Rascunho);
            e.Property(x => x.Previsao).HasColumnName("previsao");
            e.Property(x => x.Observacao).HasColumnName("observacao");
            e.Property(x => x.EnviadaEm).HasColumnName("enviada_em");
            e.HasIndex(x => new { x.Status, x.Previsao }).HasDatabaseName("compra_status");
            e.HasIndex(x => x.FornecedorId).HasDatabaseName("compra_fornecedor");
        });

        m.Entity<CompraItem>(e =>
        {
            e.ToTable("compra_item", t =>
            {
                t.HasCheckConstraint("ck_compra_item_embalagens", "embalagens > 0");
                t.HasCheckConstraint("ck_compra_item_quantidade_por_embalagem", "quantidade_por_embalagem > 0");
                t.HasCheckConstraint("ck_compra_item_quantidade_total", "quantidade_total > 0");
                t.HasCheckConstraint("ck_compra_item_preco_total", "preco_total >= 0");
            });
            Id(e);
            e.Property(x => x.CompraId).HasColumnName("compra_id");
            e.HasOne<Compra>().WithMany().HasForeignKey(x => x.CompraId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.InsumoId).HasColumnName("insumo_id");
            e.HasOne<Insumo>().WithMany().HasForeignKey(x => x.InsumoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Embalagens).HasColumnName("embalagens").HasColumnType("numeric(12,3)");
            e.Property(x => x.QuantidadePorEmbalagem).HasColumnName("quantidade_por_embalagem").HasColumnType("numeric(12,3)");
            e.Property(x => x.QuantidadeTotal).HasColumnName("quantidade_total").HasColumnType("numeric(12,3)");
            e.Property(x => x.PrecoTotal).HasColumnName("preco_total").HasColumnType("numeric(12,2)");
            e.HasIndex(x => new { x.CompraId, x.InsumoId }).IsUnique();
        });

        m.Entity<CompraItemPedido>(e =>
        {
            e.ToTable("compra_item_pedido", t => t.HasCheckConstraint("ck_compra_item_pedido_quantidade", "quantidade > 0"));
            e.HasKey(x => new { x.CompraItemId, x.PedidoId });
            e.Property(x => x.CompraItemId).HasColumnName("compra_item_id");
            e.HasOne<CompraItem>().WithMany().HasForeignKey(x => x.CompraItemId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.PedidoId).HasColumnName("pedido_id");
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Quantidade).HasColumnName("quantidade").HasColumnType("numeric(12,3)");
        });

        m.Entity<CompraRecebimento>(e =>
        {
            e.ToTable("compra_recebimento");
            Id(e);
            CriadoEm(e);
            e.Property(x => x.CompraId).HasColumnName("compra_id");
            e.HasOne<Compra>().WithMany().HasForeignKey(x => x.CompraId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.RecebidoEm).HasColumnName("recebido_em");
            e.Property(x => x.ChaveIdempotencia).HasColumnName("chave_idempotencia").HasMaxLength(64);
            e.HasIndex(x => x.ChaveIdempotencia).IsUnique().HasDatabaseName("compra_recebimento_chave_unica");
            e.Property(x => x.CriadoPor).HasColumnName("criado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPor);
        });

        m.Entity<MovimentoEstoque>(e =>
        {
            e.ToTable("movimento_estoque", t =>
            {
                t.HasCheckConstraint("ck_movimento_estoque_quantidade", "quantidade <> 0");
                // Pelo texto: um valor novo do enum não pode ser usado na mesma transação da migração que o cria.
                t.HasCheckConstraint("ck_movimento_estoque_sinal",
                    "CASE WHEN tipo::text IN ('entrada_compra', 'sobra') THEN quantidade > 0 " +
                    "WHEN tipo::text IN ('saida_manual', 'perda', 'saida_producao') THEN quantidade < 0 ELSE true END");
                t.HasCheckConstraint("ck_movimento_estoque_motivo",
                    "tipo::text NOT IN ('saida_manual', 'perda', 'ajuste', 'estorno') OR btrim(coalesce(observacao, '')) <> ''");
                t.HasCheckConstraint("ck_movimento_estoque_estorno", "(tipo::text = 'estorno') = (estorna_id IS NOT NULL)");
                t.HasCheckConstraint("ck_movimento_estoque_item", "(tipo::text = 'saida_producao') = (item_id IS NOT NULL)");
                t.HasCheckConstraint("ck_movimento_estoque_custo_unitario", "custo_unitario >= 0");
            });
            Id(e);
            CriadoEm(e);
            e.Property(x => x.InsumoId).HasColumnName("insumo_id");
            e.HasOne<Insumo>().WithMany().HasForeignKey(x => x.InsumoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Tipo).HasColumnName("tipo");
            e.Property(x => x.Quantidade).HasColumnName("quantidade").HasColumnType("numeric(12,3)");
            e.Property(x => x.CustoUnitario).HasColumnName("custo_unitario").HasColumnType("numeric(12,4)");
            e.Property(x => x.CompraRecebimentoId).HasColumnName("compra_recebimento_id");
            e.HasOne<CompraRecebimento>().WithMany().HasForeignKey(x => x.CompraRecebimentoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.CompraItemId).HasColumnName("compra_item_id");
            e.HasOne<CompraItem>().WithMany().HasForeignKey(x => x.CompraItemId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Observacao).HasColumnName("observacao");
            e.Property(x => x.CriadoPor).HasColumnName("criado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPor);
            e.HasIndex(x => new { x.InsumoId, x.CriadoEm }).HasDatabaseName("movimento_estoque_insumo");
            e.HasIndex(x => new { x.CompraRecebimentoId, x.CompraItemId }).IsUnique().HasDatabaseName("movimento_estoque_recebimento_item");
            e.Property(x => x.EstornaId).HasColumnName("estorna_id");
            e.HasOne<MovimentoEstoque>().WithMany().HasForeignKey(x => x.EstornaId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.EstornaId).IsUnique().HasFilter("estorna_id IS NOT NULL").HasDatabaseName("movimento_estoque_estorno_unico");
            e.Property(x => x.InventarioId).HasColumnName("inventario_id");
            e.HasOne<Inventario>().WithMany().HasForeignKey(x => x.InventarioId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.ChaveIdempotencia).HasColumnName("chave_idempotencia").HasMaxLength(64);
            e.HasIndex(x => x.ChaveIdempotencia).IsUnique().HasDatabaseName("movimento_estoque_chave_unica");
            e.Property(x => x.ItemId).HasColumnName("item_id");
            e.HasOne<ItemVersao>().WithMany().HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.NoAction);
            // Uma baixa por item e insumo (RN86). O filtro não cita o tipo: valor novo de enum não entra em índice na migração.
            e.HasIndex(x => new { x.ItemId, x.InsumoId }).IsUnique().HasFilter("item_id IS NOT NULL AND estorna_id IS NULL")
                .HasDatabaseName("movimento_estoque_baixa_unica");
            // Para somar o saldo só pelo índice (não há tabela de saldo, RN82).
            e.HasIndex(x => x.InsumoId, "movimento_estoque_saldo").IncludeProperties(x => x.Quantidade);
            // O gatilho de somente inclusão é criado na migração.
        });
    }
}
