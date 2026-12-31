using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Estoque.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Infra.Banco;

/// <summary>O livro (<c>movimento_estoque</c>) nasceu com Compras; aqui fica a contagem.</summary>
public sealed partial class MaunzDbContext
{
    private static void MapearEstoque(ModelBuilder m)
    {
        m.Entity<Inventario>(e =>
        {
            e.ToTable("inventario");
            Id(e);
            e.Property(x => x.ContadoEm).HasColumnName("contado_em").HasDefaultValueSql("now()");
            e.Property(x => x.Observacao).HasColumnName("observacao");
            e.Property(x => x.CriadoPor).HasColumnName("criado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPor);
            e.Property(x => x.Chave).HasColumnName("chave").HasMaxLength(64);
            e.HasIndex(x => x.Chave).IsUnique().HasDatabaseName("inventario_chave_unica");
        });

        m.Entity<InventarioItem>(e =>
        {
            e.ToTable("inventario_item", t => t.HasCheckConstraint("ck_inventario_item_contado", "contado >= 0"));
            e.HasKey(x => new { x.InventarioId, x.InsumoId });
            e.Property(x => x.InventarioId).HasColumnName("inventario_id");
            e.HasOne<Inventario>().WithMany().HasForeignKey(x => x.InventarioId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.InsumoId).HasColumnName("insumo_id");
            e.HasOne<Insumo>().WithMany().HasForeignKey(x => x.InsumoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.SaldoSistema).HasColumnName("saldo_sistema").HasColumnType("numeric(12,3)");
            e.Property(x => x.Contado).HasColumnName("contado").HasColumnType("numeric(12,3)");
        });
    }
}
