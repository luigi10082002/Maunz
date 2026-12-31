using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Infra.Banco;

public sealed partial class MaunzDbContext
{
    public DbSet<CategoriaDespesa> CategoriasDespesa => Set<CategoriaDespesa>();
    public DbSet<ContaPagar> ContasPagar => Set<ContaPagar>();
    public DbSet<Pagamento> Pagamentos => Set<Pagamento>();
    public DbSet<LancamentoCaixa> LancamentosCaixa => Set<LancamentoCaixa>();

    private static void MapearPagar(ModelBuilder m)
    {
        m.Entity<CategoriaDespesa>(e =>
        {
            e.ToTable("categoria_despesa");
            Id(e);
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(60);
            e.Property(x => x.Ativo).HasColumnName("ativo").HasDefaultValue(true);
            // O índice único por lower(nome) entre as ativas é criado na migração.
        });

        m.Entity<ContaPagar>(e =>
        {
            e.ToTable("conta_pagar", t =>
            {
                t.HasCheckConstraint("ck_conta_pagar_versao", "versao > 0");
                t.HasCheckConstraint("ck_conta_pagar_valor", "valor > 0");
                t.HasCheckConstraint("ck_conta_pagar_parcela", "parcela BETWEEN 1 AND total_parcelas");
            });
            MapearRastroSemExclusao(e);
            e.Property(x => x.FornecedorId).HasColumnName("fornecedor_id");
            e.HasOne<Fornecedor>().WithMany().HasForeignKey(x => x.FornecedorId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.CompraId).HasColumnName("compra_id");
            e.HasOne<Compra>().WithMany().HasForeignKey(x => x.CompraId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.CategoriaId).HasColumnName("categoria_id");
            e.HasOne<CategoriaDespesa>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Descricao).HasColumnName("descricao").HasMaxLength(200);
            e.Property(x => x.Parcela).HasColumnName("parcela");
            e.Property(x => x.TotalParcelas).HasColumnName("total_parcelas");
            e.Property(x => x.Valor).HasColumnName("valor").HasColumnType("numeric(12,2)");
            e.Property(x => x.Vencimento).HasColumnName("vencimento");
            e.Property(x => x.CanceladaEm).HasColumnName("cancelada_em");
            e.HasIndex(x => new { x.CompraId, x.Parcela }).IsUnique().HasFilter("cancelada_em IS NULL").HasDatabaseName("conta_pagar_compra_parcela");
            e.HasIndex(x => x.Vencimento).HasFilter("cancelada_em IS NULL").HasDatabaseName("conta_pagar_vencimento");
        });

        m.Entity<Pagamento>(e =>
        {
            e.ToTable("pagamento", t =>
            {
                t.HasCheckConstraint("ck_pagamento_valor", "valor > 0");
                t.HasCheckConstraint("ck_pagamento_estorno", "(estornado_em IS NULL) = (estornado_por IS NULL)");
                // coalesce: com o motivo nulo, trim() daria nulo e o CHECK passaria.
                t.HasCheckConstraint("ck_pagamento_motivo_estorno", "estornado_em IS NULL OR coalesce(trim(motivo_estorno), '') <> ''");
            });
            Id(e);
            CriadoEm(e);
            e.Property(x => x.ContaId).HasColumnName("conta_id");
            e.HasOne<ContaPagar>().WithMany().HasForeignKey(x => x.ContaId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Valor).HasColumnName("valor").HasColumnType("numeric(12,2)");
            e.Property(x => x.Forma).HasColumnName("forma");
            e.HasOne<FormaPagamento>().WithMany().HasForeignKey(x => x.Forma).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.PagoEm).HasColumnName("pago_em");
            e.Property(x => x.ChaveIdempotencia).HasColumnName("chave_idempotencia").HasMaxLength(64);
            e.HasIndex(x => x.ChaveIdempotencia).IsUnique().HasDatabaseName("pagamento_chave_unica");
            e.Property(x => x.EstornadoPor).HasColumnName("estornado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.EstornadoPor);
            e.Property(x => x.EstornadoEm).HasColumnName("estornado_em");
            e.Property(x => x.MotivoEstorno).HasColumnName("motivo_estorno");
            e.Property(x => x.CriadoPor).HasColumnName("criado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPor);
            e.HasIndex(x => x.ContaId).HasDatabaseName("pagamento_conta");
            e.HasIndex(x => x.PagoEm).HasDatabaseName("pagamento_data");
            // O gatilho que só deixa preencher o estorno é criado na migração.
        });

        m.Entity<LancamentoCaixa>(e =>
        {
            e.ToTable("lancamento_caixa", t =>
            {
                t.HasCheckConstraint("ck_lancamento_caixa_valor", "valor <> 0");
                t.HasCheckConstraint("ck_lancamento_caixa_descricao", "btrim(descricao) <> ''");
            });
            Id(e);
            CriadoEm(e);
            e.Property(x => x.Data).HasColumnName("data");
            e.Property(x => x.Valor).HasColumnName("valor").HasColumnType("numeric(12,2)");
            e.Property(x => x.Descricao).HasColumnName("descricao").HasMaxLength(200);
            e.Property(x => x.CategoriaId).HasColumnName("categoria_id");
            e.HasOne<CategoriaDespesa>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.ChaveIdempotencia).HasColumnName("chave_idempotencia").HasMaxLength(64);
            e.HasIndex(x => x.ChaveIdempotencia).IsUnique().HasDatabaseName("lancamento_caixa_chave_unica");
            e.Property(x => x.EstornaId).HasColumnName("estorna_id");
            e.HasOne<LancamentoCaixa>().WithMany().HasForeignKey(x => x.EstornaId).OnDelete(DeleteBehavior.NoAction);
            e.HasIndex(x => x.EstornaId).IsUnique().HasFilter("estorna_id IS NOT NULL").HasDatabaseName("lancamento_caixa_estorno_unico");
            e.Property(x => x.CriadoPor).HasColumnName("criado_por");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPor);
            e.HasIndex(x => x.Data).HasDatabaseName("lancamento_caixa_data");
            // O gatilho de somente inclusão é criado na migração.
        });
    }
}
