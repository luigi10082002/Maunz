using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Infra.Banco;

public sealed class MaunzDbContext(DbContextOptions<MaunzDbContext> opcoes) : DbContext(opcoes)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<UsuarioPapel> UsuarioPapeis => Set<UsuarioPapel>();
    public DbSet<Papelaria> Papelarias => Set<Papelaria>();
    public DbSet<Auditoria> Auditorias => Set<Auditoria>();

    /// <summary>Liga os enums do banco ao C#. Usado aqui e nas opções do EF.</summary>
    public static void MapearEnums(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder o)
    {
        o.MapEnum<PapelAcesso>("papel_acesso");
        o.MapEnum<AcaoAuditoria>("acao_auditoria");
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.HasPostgresEnum<PapelAcesso>("papel_acesso");
        m.HasPostgresEnum<AcaoAuditoria>("acao_auditoria");

        m.Entity<Usuario>(e =>
        {
            e.ToTable("usuario");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.KeycloakSub).HasColumnName("keycloak_sub");
            e.HasIndex(x => x.KeycloakSub).IsUnique();
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(120);
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(254);
            // O índice por lower(email) é criado na migração (o EF não modela índice por expressão).
            e.Property(x => x.Telefone).HasColumnName("telefone").HasMaxLength(20);
            e.Property(x => x.Ativo).HasColumnName("ativo").HasDefaultValue(true);
            e.Property(x => x.CriadoEm).HasColumnName("criado_em").HasDefaultValueSql("now()");
            e.Property(x => x.AtualizadoEm).HasColumnName("atualizado_em").HasDefaultValueSql("now()");
            e.HasMany(x => x.Papeis).WithOne().HasForeignKey(p => p.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Papeis).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        m.Entity<UsuarioPapel>(e =>
        {
            e.ToTable("usuario_papel");
            e.HasKey(x => new { x.UsuarioId, x.Papel });
            e.Property(x => x.UsuarioId).HasColumnName("usuario_id");
            e.Property(x => x.Papel).HasColumnName("papel");
            e.Property(x => x.AtualizadoEm).HasColumnName("atualizado_em").HasDefaultValueSql("now()");
        });

        m.Entity<Papelaria>(e =>
        {
            e.ToTable("papelaria", t =>
            {
                t.HasCheckConstraint("ck_papelaria_id", "id = 1");
                t.HasCheckConstraint("ck_papelaria_percentual_sinal", "percentual_sinal BETWEEN 0 AND 100");
                t.HasCheckConstraint("ck_papelaria_dias_retencao_foto", "dias_retencao_foto > 0");
                t.HasCheckConstraint("ck_papelaria_anos_retencao_financeiro", "anos_retencao_financeiro > 0");
                t.HasCheckConstraint("ck_papelaria_dias_lembrete_sinal", "dias_lembrete_sinal > 0");
                t.HasCheckConstraint("ck_papelaria_versao_termos", "versao_termos > 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("1").ValueGeneratedNever();
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(120);
            e.Property(x => x.Telefone).HasColumnName("telefone").HasMaxLength(20);
            e.Property(x => x.PercentualSinal).HasColumnName("percentual_sinal").HasColumnType("numeric(5,2)").HasDefaultValue(50m);
            e.Property(x => x.DiasRetencaoFoto).HasColumnName("dias_retencao_foto");
            e.Property(x => x.AnosRetencaoFinanceiro).HasColumnName("anos_retencao_financeiro").HasDefaultValue((short)5);
            e.Property(x => x.DiasLembreteSinal).HasColumnName("dias_lembrete_sinal").HasDefaultValue((short)3);
            e.Property(x => x.VersaoTermos).HasColumnName("versao_termos").HasDefaultValue((short)1);
            e.Property(x => x.TextoConfirmacao).HasColumnName("texto_confirmacao");
        });

        m.Entity<Auditoria>(e =>
        {
            e.ToTable("auditoria");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.UsuarioId).HasColumnName("usuario_id");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId);
            e.Property(x => x.Tabela).HasColumnName("tabela").HasMaxLength(60);
            e.Property(x => x.RegistroId).HasColumnName("registro_id");
            e.Property(x => x.Acao).HasColumnName("acao");
            e.Property(x => x.Alteracoes).HasColumnName("alteracoes").HasColumnType("jsonb");
            e.Property(x => x.CriadoEm).HasColumnName("criado_em").HasDefaultValueSql("now()");
            e.HasIndex(x => new { x.Tabela, x.RegistroId, x.CriadoEm }).HasDatabaseName("auditoria_registro");
        });
    }
}

public static class MaunzDbContextExtensoes
{
    /// <summary>Aplica as migrações e recarrega os tipos do Npgsql: os enums nascem na migração, depois da primeira conexão.</summary>
    public static async Task MigrarAsync(this MaunzDbContext banco, CancellationToken ct = default)
    {
        await banco.Database.MigrateAsync(ct);
        if (banco.Database.GetDbConnection() is not Npgsql.NpgsqlConnection conexao) return;
        await conexao.OpenAsync(ct);
        await conexao.ReloadTypesAsync(ct);
        await conexao.CloseAsync();
    }
}
