using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Infra.Banco;

public sealed partial class MaunzDbContext
{
    public DbSet<FormaPagamento> FormasPagamento => Set<FormaPagamento>();
    public DbSet<Recebimento> Recebimentos => Set<Recebimento>();
    public DbSet<Devolucao> Devolucoes => Set<Devolucao>();

    private static void MapearEnumsReceber(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder o)
    {
        o.MapEnum<FormaRecebimento>("forma_recebimento");
        o.MapEnum<CausaDevolucao>("causa_devolucao");
    }

    private static void MapearReceber(ModelBuilder m)
    {
        m.HasPostgresEnum<FormaRecebimento>("forma_recebimento");
        m.HasPostgresEnum<CausaDevolucao>("causa_devolucao");

        m.Entity<FormaPagamento>(e =>
        {
            e.ToTable("forma_pagamento", t =>
            {
                t.HasCheckConstraint("ck_forma_pagamento_maximo_parcelas", "maximo_parcelas BETWEEN 1 AND 24");
                t.HasCheckConstraint("ck_forma_pagamento_parcelamento", "maximo_parcelas = 1 OR forma = 'cartao_credito'");
            });
            e.HasKey(x => x.Forma);
            e.Property(x => x.Forma).HasColumnName("forma").ValueGeneratedNever();
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(40);
            e.Property(x => x.Ativo).HasColumnName("ativo").HasDefaultValue(true);
            e.Property(x => x.MaximoParcelas).HasColumnName("maximo_parcelas").HasDefaultValue((short)1);
            e.Property(x => x.Versao).IsRowVersion();
        });

        m.Entity<Recebimento>(e =>
        {
            e.ToTable("recebimento", t =>
            {
                t.HasCheckConstraint("ck_recebimento_valor", "valor > 0");
                t.HasCheckConstraint("ck_recebimento_parcelas", "parcelas BETWEEN 1 AND 24");
                t.HasCheckConstraint("ck_recebimento_parcelamento", "parcelas = 1 OR forma = 'cartao_credito'");
                t.HasCheckConstraint("ck_recebimento_estorno", "(estornado_em IS NULL) = (estornado_por IS NULL)");
                // coalesce: com o motivo nulo, trim() daria nulo e o CHECK passaria.
                t.HasCheckConstraint("ck_recebimento_motivo_estorno", "estornado_em IS NULL OR coalesce(trim(motivo_estorno), '') <> ''");
            });
            Id(e);
            CriadoEm(e);
            e.Property(x => x.ContaId).HasColumnName("conta_id");
            e.HasOne<ContaReceber>().WithMany().HasForeignKey(x => x.ContaId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Valor).HasColumnName("valor").HasColumnType("numeric(12,2)");
            e.Property(x => x.Forma).HasColumnName("forma");
            e.HasOne<FormaPagamento>().WithMany().HasForeignKey(x => x.Forma).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Parcelas).HasColumnName("parcelas").HasDefaultValue((short)1);
            e.Property(x => x.RecebidoEm).HasColumnName("recebido_em");
            e.Property(x => x.ChaveIdempotencia).HasColumnName("chave_idempotencia").HasMaxLength(64);
            e.HasIndex(x => x.ChaveIdempotencia).IsUnique().HasDatabaseName("recebimento_chave_unica");
            e.Property(x => x.EstornadoPor).HasColumnName("estornado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.EstornadoPor);
            e.Property(x => x.EstornadoEm).HasColumnName("estornado_em");
            e.Property(x => x.MotivoEstorno).HasColumnName("motivo_estorno");
            e.Property(x => x.CriadoPor).HasColumnName("criado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPor);
            e.HasIndex(x => x.ContaId).HasDatabaseName("recebimento_conta");
            e.HasIndex(x => x.RecebidoEm).HasDatabaseName("recebimento_data");
            // O gatilho que só deixa preencher o estorno é criado na migração.
        });

        m.Entity<Devolucao>(e =>
        {
            e.ToTable("devolucao", t =>
            {
                t.HasCheckConstraint("ck_devolucao_valor", "valor > 0");
                t.HasCheckConstraint("ck_devolucao_custo_retido", "custo_retido >= 0");
                t.HasCheckConstraint("ck_devolucao_causa_custo", "causa = 'desistencia_depois_compra' OR custo_retido = 0");
            });
            Id(e);
            CriadoEm(e);
            e.Property(x => x.PedidoId).HasColumnName("pedido_id");
            e.HasOne<Pedido>().WithMany().HasForeignKey(x => x.PedidoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Valor).HasColumnName("valor").HasColumnType("numeric(12,2)");
            e.Property(x => x.Forma).HasColumnName("forma");
            e.HasOne<FormaPagamento>().WithMany().HasForeignKey(x => x.Forma).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.DevolvidoEm).HasColumnName("devolvido_em");
            e.Property(x => x.Causa).HasColumnName("causa");
            e.Property(x => x.CustoRetido).HasColumnName("custo_retido").HasColumnType("numeric(12,2)").HasDefaultValue(0m);
            e.Property(x => x.Motivo).HasColumnName("motivo");
            e.Property(x => x.ChaveIdempotencia).HasColumnName("chave_idempotencia").HasMaxLength(64);
            e.HasIndex(x => x.ChaveIdempotencia).IsUnique().HasDatabaseName("devolucao_chave_unica");
            e.Property(x => x.CriadoPor).HasColumnName("criado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPor);
            e.HasIndex(x => x.PedidoId).HasDatabaseName("devolucao_pedido");
        });
    }
}
