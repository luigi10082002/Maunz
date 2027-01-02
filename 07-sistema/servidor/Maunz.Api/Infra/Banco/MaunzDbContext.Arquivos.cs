using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Infra.Banco;

public sealed partial class MaunzDbContext
{
    public DbSet<Arquivo> Arquivos => Set<Arquivo>();
    public DbSet<ItemArquivo> ItemArquivos => Set<ItemArquivo>();
    public DbSet<SolicitacaoArquivo> SolicitacaoArquivos => Set<SolicitacaoArquivo>();

    private static void MapearArquivos(ModelBuilder m)
    {
        m.HasPostgresEnum<TipoArquivo>("tipo_arquivo");

        m.Entity<Arquivo>(e =>
        {
            e.ToTable("arquivo", t =>
            {
                t.HasCheckConstraint("ck_arquivo_tamanho_bytes", "tamanho_bytes > 0");
                t.HasCheckConstraint("ck_arquivo_tentativas_exclusao", "tentativas_exclusao >= 0");
                t.HasCheckConstraint("ck_arquivo_objeto_apagado", "objeto_apagado_em IS NULL OR excluido_em IS NOT NULL");
            });
            Id(e);
            CriadoEm(e);
            e.Property(x => x.UsuarioId).HasColumnName("usuario_id");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Tipo).HasColumnName("tipo");
            e.Property(x => x.Chave).HasColumnName("chave");
            e.HasIndex(x => x.Chave).IsUnique();
            e.Property(x => x.Mime).HasColumnName("mime").HasMaxLength(60);
            e.Property(x => x.TamanhoBytes).HasColumnName("tamanho_bytes");
            e.Property(x => x.LarguraPx).HasColumnName("largura_px");
            e.Property(x => x.AlturaPx).HasColumnName("altura_px");
            e.Property(x => x.ExcluidoEm).HasColumnName("excluido_em");
            e.Property(x => x.ObjetoApagadoEm).HasColumnName("objeto_apagado_em");
            e.HasIndex(x => x.UsuarioId).HasDatabaseName("arquivo_usuario");
            e.Property(x => x.TentativasExclusao).HasColumnName("tentativas_exclusao").HasDefaultValue((short)0);
            e.Property(x => x.ErroExclusao).HasColumnName("erro_exclusao");
            e.HasIndex(x => x.CriadoEm).HasDatabaseName("arquivo_a_excluir").HasFilter("excluido_em IS NULL");
            e.HasIndex(x => x.Id).HasDatabaseName("arquivo_objeto_pendente").HasFilter("excluido_em IS NOT NULL AND objeto_apagado_em IS NULL");
        });

        m.Entity<ItemArquivo>(e =>
        {
            e.ToTable("item_arquivo");
            e.HasKey(x => new { x.ItemId, x.ArquivoId });
            e.Property(x => x.ItemId).HasColumnName("item_id");
            e.Property(x => x.ArquivoId).HasColumnName("arquivo_id");
            e.HasOne<Arquivo>().WithMany().HasForeignKey(x => x.ArquivoId).OnDelete(DeleteBehavior.NoAction);
        });

        m.Entity<SolicitacaoArquivo>(e =>
        {
            e.ToTable("solicitacao_arquivo");
            e.HasKey(x => new { x.SolicitacaoId, x.ArquivoId });
            e.Property(x => x.SolicitacaoId).HasColumnName("solicitacao_id");
            e.Property(x => x.ArquivoId).HasColumnName("arquivo_id");
            e.HasOne<Solicitacao>().WithMany().HasForeignKey(x => x.SolicitacaoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Arquivo>().WithMany().HasForeignKey(x => x.ArquivoId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
