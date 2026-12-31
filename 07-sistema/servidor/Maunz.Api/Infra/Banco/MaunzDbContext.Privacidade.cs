using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Privacidade.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Infra.Banco;

public sealed partial class MaunzDbContext
{
    public DbSet<PedidoTitular> PedidosTitular => Set<PedidoTitular>();

    private static void MapearPrivacidade(ModelBuilder m) => m.Entity<PedidoTitular>(e =>
    {
        e.ToTable("pedido_titular", t =>
        {
            t.HasCheckConstraint("ck_pedido_titular_tipo", "tipo IN ('copia', 'exclusao')");
            t.HasCheckConstraint("ck_pedido_titular_status", "status IN ('pendente', 'concluido', 'recusado')");
        });
        Id(e);
        e.Property(x => x.ClienteId).HasColumnName("cliente_id");
        e.HasOne<Cliente>().WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.NoAction);
        e.Property(x => x.Tipo).HasColumnName("tipo");
        e.Property(x => x.Status).HasColumnName("status").HasDefaultValue(PedidoTitular.Pendente);
        e.Property(x => x.Motivo).HasColumnName("motivo");
        e.Property(x => x.PedidoEm).HasColumnName("pedido_em").HasDefaultValueSql("now()");
        e.Property(x => x.AtendidoEm).HasColumnName("atendido_em");
        e.Property(x => x.AtendidoPor).HasColumnName("atendido_por");
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.AtendidoPor);
        e.HasIndex(x => new { x.ClienteId, x.Tipo }).IsUnique().HasFilter("status = 'pendente'").HasDatabaseName("pedido_titular_pendente_unico");
    });
}
