using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Infra.Banco;

public sealed partial class MaunzDbContext(DbContextOptions<MaunzDbContext> opcoes) : DbContext(opcoes)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<UsuarioPapel> UsuarioPapeis => Set<UsuarioPapel>();
    public DbSet<Papelaria> Papelarias => Set<Papelaria>();
    public DbSet<Auditoria> Auditorias => Set<Auditoria>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Fornecedor> Fornecedores => Set<Fornecedor>();
    public DbSet<Insumo> Insumos => Set<Insumo>();
    public DbSet<InsumoFornecedor> InsumoFornecedores => Set<InsumoFornecedor>();
    public DbSet<Papel> Papeis => Set<Papel>();
    public DbSet<Modelo> Modelos => Set<Modelo>();
    public DbSet<Parte> Partes => Set<Parte>();
    public DbSet<Opcao> Opcoes => Set<Opcao>();
    public DbSet<Incompatibilidade> Incompatibilidades => Set<Incompatibilidade>();
    public DbSet<Dependencia> Dependencias => Set<Dependencia>();
    public DbSet<AreaPersonalizavel> Areas => Set<AreaPersonalizavel>();
    public DbSet<Fonte> Fontes => Set<Fonte>();
    public DbSet<AreaFonte> AreaFontes => Set<AreaFonte>();
    public DbSet<FichaTecnica> Fichas => Set<FichaTecnica>();
    public DbSet<FichaTecnicaItem> FichaItens => Set<FichaTecnicaItem>();

    /// <summary>Liga os enums do banco ao C#. Usado aqui e nas opções do EF.</summary>
    public static void MapearEnums(Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure.NpgsqlDbContextOptionsBuilder o)
    {
        o.MapEnum<PapelAcesso>("papel_acesso");
        o.MapEnum<AcaoAuditoria>("acao_auditoria");
        o.MapEnum<UnidadeMedida>("unidade_medida");
        o.MapEnum<PermissaoParte>("permissao_parte");
        o.MapEnum<FacePeca>("face_peca");
        o.MapEnum<TipoArea>("tipo_area");
        o.MapEnum<OrigemConsumo>("origem_consumo");
        o.MapEnum<TipoConsumo>("tipo_consumo");
        MapearEnumsPedidos(o);
        MapearEnumsReceber(o);
        MapearEnumsCompras(o);
        o.MapEnum<TipoArquivo>("tipo_arquivo");
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.HasPostgresEnum<PapelAcesso>("papel_acesso");
        m.HasPostgresEnum<AcaoAuditoria>("acao_auditoria");
        m.HasPostgresEnum<UnidadeMedida>("unidade_medida");
        m.HasPostgresEnum<PermissaoParte>("permissao_parte");
        m.HasPostgresEnum<FacePeca>("face_peca");
        m.HasPostgresEnum<TipoArea>("tipo_area");
        m.HasPostgresEnum<OrigemConsumo>("origem_consumo");
        m.HasPostgresEnum<TipoConsumo>("tipo_consumo");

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
            e.Property(x => x.DiasRetencaoFoto).HasColumnName("dias_retencao_foto").HasDefaultValue((short)90);
            e.Property(x => x.AnosRetencaoFinanceiro).HasColumnName("anos_retencao_financeiro").HasDefaultValue((short)5);
            e.Property(x => x.DiasLembreteSinal).HasColumnName("dias_lembrete_sinal").HasDefaultValue((short)3);
            e.Property(x => x.VersaoTermos).HasColumnName("versao_termos").HasDefaultValue((short)1);
            e.Property(x => x.TextoConfirmacao).HasColumnName("texto_confirmacao");
            e.Property(x => x.TextoTermos).HasColumnName("texto_termos").HasDefaultValue("");
            e.Property(x => x.TextoPrivacidade).HasColumnName("texto_privacidade").HasDefaultValue("");
            e.Property(x => x.Fuso).HasColumnName("fuso").HasMaxLength(60).HasDefaultValue(Papelaria.FusoPadrao);
            e.Property(x => x.Tema).HasColumnName("tema").HasColumnType("jsonb");
            e.Property(x => x.LogoChave).HasColumnName("logo_chave").HasMaxLength(80);
            e.Property(x => x.Versao).IsRowVersion();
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

        MapearCadastros(m);
        MapearCatalogo(m);
        MapearFichaTecnica(m);
        MapearPedidos(m);
        MapearReceber(m);
        MapearCompras(m);
        MapearPagar(m);
        MapearEstoque(m);
        MapearArquivos(m);
        MapearPrivacidade(m);
    }

    private static void MapearRastro<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> e) where T : RegistroRastreado
    {
        MapearRastroSemExclusao(e);
        e.Property(x => x.ExcluidoEm).HasColumnName("excluido_em");
        e.HasQueryFilter(x => x.ExcluidoEm == null);
    }

    private static void MapearRastroSemExclusao<T>(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<T> e) where T : RegistroComRastro
    {
        e.HasKey(x => x.Id);
        e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
        e.Property(x => x.CriadoEm).HasColumnName("criado_em").HasDefaultValueSql("now()");
        e.Property(x => x.CriadoPor).HasColumnName("criado_por");
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CriadoPor);
        e.Property(x => x.AtualizadoEm).HasColumnName("atualizado_em").HasDefaultValueSql("now()");
        e.Property(x => x.AtualizadoPor).HasColumnName("atualizado_por");
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.AtualizadoPor);
        e.Property(x => x.Versao).HasColumnName("versao").HasDefaultValue(1).IsConcurrencyToken();
    }

    private static void MapearCadastros(ModelBuilder m)
    {
        m.Entity<Cliente>(e =>
        {
            e.ToTable("cliente", t =>
            {
                t.HasCheckConstraint("ck_cliente_versao", "versao > 0");
                t.HasCheckConstraint("ck_cliente_contato", "anonimizado_em IS NOT NULL OR email IS NOT NULL OR telefone IS NOT NULL");
            });
            MapearRastro(e);
            e.Property(x => x.AnonimizadoEm).HasColumnName("anonimizado_em");
            e.Property(x => x.UsuarioId).HasColumnName("usuario_id");
            e.HasOne<Usuario>().WithOne().HasForeignKey<Cliente>(x => x.UsuarioId);
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(120);
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(254);
            e.Property(x => x.Telefone).HasColumnName("telefone").HasMaxLength(20);
            e.Property(x => x.Cpf).HasColumnName("cpf").HasMaxLength(11);
            e.Property(x => x.Observacao).HasColumnName("observacao");
            // O índice parcial por lower(email) é criado na migração (o EF não modela índice por expressão).
        });

        m.Entity<Fornecedor>(e =>
        {
            e.ToTable("fornecedor", t => t.HasCheckConstraint("ck_fornecedor_versao", "versao > 0"));
            MapearRastro(e);
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(120);
            e.Property(x => x.Contato).HasColumnName("contato").HasMaxLength(120);
            e.Property(x => x.Telefone).HasColumnName("telefone").HasMaxLength(20);
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(254);
            e.Property(x => x.Observacao).HasColumnName("observacao");
            e.Property(x => x.PrazoEntregaDias).HasColumnName("prazo_entrega_dias");
            e.Property(x => x.CondicaoPagamento).HasColumnName("condicao_pagamento").HasMaxLength(120);
        });

        m.Entity<Insumo>(e =>
        {
            e.ToTable("insumo", t =>
            {
                t.HasCheckConstraint("ck_insumo_versao", "versao > 0");
                t.HasCheckConstraint("ck_insumo_custo_unitario", "custo_unitario >= 0");
                t.HasCheckConstraint("ck_insumo_estoque_minimo", "estoque_minimo >= 0");
            });
            MapearRastro(e);
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(120);
            e.Property(x => x.Unidade).HasColumnName("unidade");
            e.Property(x => x.CustoUnitario).HasColumnName("custo_unitario").HasColumnType("numeric(12,4)").HasDefaultValue(0m);
            e.Property(x => x.EstoqueMinimo).HasColumnName("estoque_minimo").HasColumnType("numeric(12,3)").HasDefaultValue(0m);
            // O índice único parcial por lower(nome) é criado na migração.
        });

        m.Entity<InsumoFornecedor>(e =>
        {
            e.ToTable("insumo_fornecedor", t =>
            {
                t.HasCheckConstraint("ck_insumo_fornecedor_ultimo_custo", "ultimo_custo >= 0");
                t.HasCheckConstraint("ck_insumo_fornecedor_quantidade_por_embalagem", "quantidade_por_embalagem > 0");
            });
            e.HasKey(x => new { x.InsumoId, x.FornecedorId });
            e.Property(x => x.InsumoId).HasColumnName("insumo_id");
            e.Property(x => x.FornecedorId).HasColumnName("fornecedor_id");
            e.HasOne<Insumo>().WithMany().HasForeignKey(x => x.InsumoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Fornecedor>().WithMany().HasForeignKey(x => x.FornecedorId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.CodigoFornecedor).HasColumnName("codigo_fornecedor").HasMaxLength(40);
            e.Property(x => x.UltimoCusto).HasColumnName("ultimo_custo").HasColumnType("numeric(12,4)");
            e.Property(x => x.Preferido).HasColumnName("preferido").HasDefaultValue(false);
            e.Property(x => x.QuantidadePorEmbalagem).HasColumnName("quantidade_por_embalagem").HasColumnType("numeric(12,3)").HasDefaultValue(1m);
        });
    }

    private static void MapearCatalogo(ModelBuilder m)
    {
        m.Entity<Papel>(e =>
        {
            e.ToTable("papel", t =>
            {
                t.HasCheckConstraint("ck_papel_gramatura", "gramatura > 0");
                t.HasCheckConstraint("ck_papel_espessura_folha_mm", "espessura_folha_mm > 0");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(80);
            e.HasIndex(x => x.Nome).IsUnique();
            e.Property(x => x.Gramatura).HasColumnName("gramatura");
            e.Property(x => x.EspessuraFolhaMm).HasColumnName("espessura_folha_mm").HasColumnType("numeric(5,3)");
            e.Property(x => x.Versao).IsRowVersion();
        });

        m.Entity<Modelo>(e =>
        {
            e.ToTable("modelo", t =>
            {
                t.HasCheckConstraint("ck_modelo_versao", "versao > 0");
                t.HasCheckConstraint("ck_modelo_largura_capa_mm", "largura_capa_mm > 0");
                t.HasCheckConstraint("ck_modelo_altura_capa_mm", "altura_capa_mm > 0");
                t.HasCheckConstraint("ck_modelo_largura_miolo_mm", "largura_miolo_mm > 0");
                t.HasCheckConstraint("ck_modelo_altura_miolo_mm", "altura_miolo_mm > 0");
                t.HasCheckConstraint("ck_modelo_folhas", "folhas > 0");
                t.HasCheckConstraint("ck_modelo_espessura_capa_mm", "espessura_capa_mm > 0");
                t.HasCheckConstraint("ck_modelo_maximo_furos", "maximo_furos > 0");
                t.HasCheckConstraint("ck_modelo_lado_furo_mm", "lado_furo_mm > 0");
                t.HasCheckConstraint("ck_modelo_espaco_furos_mm", "espaco_furos_mm > 0");
                t.HasCheckConstraint("ck_modelo_margem_vertical_mm", "margem_vertical_mm >= 0");
                t.HasCheckConstraint("ck_modelo_margem_furo_mm", "margem_furo_mm > 0");
                t.HasCheckConstraint("ck_modelo_comprimento_wireo_mm", "comprimento_wireo_mm > 0");
                t.HasCheckConstraint("ck_modelo_sobra_dobra_mm", "sobra_dobra_mm >= 0");
                t.HasCheckConstraint("ck_modelo_preco_base", "preco_base >= 0");
                t.HasCheckConstraint("ck_modelo_prazo_dias_uteis", "prazo_dias_uteis > 0");
            });
            MapearRastro(e);
            e.Property(x => x.PapelId).HasColumnName("papel_id");
            e.HasOne<Papel>().WithMany().HasForeignKey(x => x.PapelId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(120);
            e.Property(x => x.Descricao).HasColumnName("descricao");
            e.Property(x => x.TipoPeca).HasColumnName("tipo_peca").HasMaxLength(30).HasDefaultValue("caderno");
            e.Property(x => x.Encadernacao).HasColumnName("encadernacao").HasMaxLength(30).HasDefaultValue("wire-o");
            e.Property(x => x.LarguraCapaMm).HasColumnName("largura_capa_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.AlturaCapaMm).HasColumnName("altura_capa_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.LarguraMioloMm).HasColumnName("largura_miolo_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.AlturaMioloMm).HasColumnName("altura_miolo_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.Folhas).HasColumnName("folhas");
            e.Property(x => x.EspessuraCapaMm).HasColumnName("espessura_capa_mm").HasColumnType("numeric(5,2)");
            e.Property(x => x.MaximoFuros).HasColumnName("maximo_furos");
            e.Property(x => x.LadoFuroMm).HasColumnName("lado_furo_mm").HasColumnType("numeric(4,2)");
            e.Property(x => x.EspacoFurosMm).HasColumnName("espaco_furos_mm").HasColumnType("numeric(5,2)");
            e.Property(x => x.MargemVerticalMm).HasColumnName("margem_vertical_mm").HasColumnType("numeric(5,2)");
            e.Property(x => x.MargemFuroMm).HasColumnName("margem_furo_mm").HasColumnType("numeric(4,2)");
            e.Property(x => x.ComprimentoWireoMm).HasColumnName("comprimento_wireo_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.SobraDobraMm).HasColumnName("sobra_dobra_mm").HasColumnType("numeric(5,2)");
            e.Property(x => x.PrecoBase).HasColumnName("preco_base").HasColumnType("numeric(12,2)");
            e.Property(x => x.PrazoDiasUteis).HasColumnName("prazo_dias_uteis");
            e.Property(x => x.Publicado).HasColumnName("publicado").HasDefaultValue(false);
        });

        m.Entity<Parte>(e =>
        {
            e.ToTable("parte");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.ModeloId).HasColumnName("modelo_id");
            e.HasOne<Modelo>().WithMany().HasForeignKey(x => x.ModeloId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Codigo).HasColumnName("codigo").HasMaxLength(30);
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(60);
            e.Property(x => x.Permissao).HasColumnName("permissao").HasDefaultValue(PermissaoParte.Fixa);
            e.Property(x => x.Obrigatoria).HasColumnName("obrigatoria").HasDefaultValue(false);
            e.Property(x => x.Ordem).HasColumnName("ordem").HasDefaultValue((short)0);
            e.HasIndex(x => new { x.ModeloId, x.Codigo }).IsUnique();
        });

        m.Entity<Opcao>(e =>
        {
            e.ToTable("opcao");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.ParteId).HasColumnName("parte_id");
            e.HasOne<Parte>().WithMany().HasForeignKey(x => x.ParteId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(80);
            e.Property(x => x.Valor).HasColumnName("valor").HasColumnType("jsonb");
            e.Property(x => x.Acrescimo).HasColumnName("acrescimo").HasColumnType("numeric(12,2)").HasDefaultValue(0m);
            e.Property(x => x.Padrao).HasColumnName("padrao").HasDefaultValue(false);
            e.Property(x => x.Ativo).HasColumnName("ativo").HasDefaultValue(true);
            e.Property(x => x.Ordem).HasColumnName("ordem").HasDefaultValue((short)0);
            // Índice único parcial (uma opção padrão por parte) criado na migração.
            e.HasIndex(x => x.ParteId).HasDatabaseName("opcao_parte");
        });

        m.Entity<Incompatibilidade>(e =>
        {
            e.ToTable("incompatibilidade", t => t.HasCheckConstraint("ck_incompatibilidade_ordem", "opcao_a_id < opcao_b_id"));
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.OpcaoAId).HasColumnName("opcao_a_id");
            e.Property(x => x.OpcaoBId).HasColumnName("opcao_b_id");
            e.HasOne<Opcao>().WithMany().HasForeignKey(x => x.OpcaoAId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Opcao>().WithMany().HasForeignKey(x => x.OpcaoBId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Mensagem).HasColumnName("mensagem").HasMaxLength(200);
            e.HasIndex(x => new { x.OpcaoAId, x.OpcaoBId }).IsUnique();
        });

        m.Entity<Dependencia>(e =>
        {
            e.ToTable("dependencia", t => t.HasCheckConstraint("ck_dependencia_propria", "opcao_id <> requer_opcao_id"));
            e.HasKey(x => new { x.OpcaoId, x.RequerOpcaoId });
            e.Property(x => x.OpcaoId).HasColumnName("opcao_id");
            e.Property(x => x.RequerOpcaoId).HasColumnName("requer_opcao_id");
            e.HasOne<Opcao>().WithMany().HasForeignKey(x => x.OpcaoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Opcao>().WithMany().HasForeignKey(x => x.RequerOpcaoId).OnDelete(DeleteBehavior.Cascade);
        });

        m.Entity<AreaPersonalizavel>(e =>
        {
            e.ToTable("area_personalizavel", t =>
            {
                t.HasCheckConstraint("ck_area_personalizavel_largura_mm", "largura_mm > 0");
                t.HasCheckConstraint("ck_area_personalizavel_altura_mm", "altura_mm > 0");
                t.HasCheckConstraint("ck_area_personalizavel_quantidade_maxima", "quantidade_maxima > 0");
                t.HasCheckConstraint("ck_area_personalizavel_limite_caracteres", "limite_caracteres > 0");
                t.HasCheckConstraint("ck_area_personalizavel_tamanho", "tamanho_max_mm >= tamanho_min_mm");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.ParteId).HasColumnName("parte_id");
            e.HasOne<Parte>().WithOne().HasForeignKey<AreaPersonalizavel>(x => x.ParteId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Face).HasColumnName("face").HasDefaultValue(FacePeca.Frente);
            e.Property(x => x.Tipo).HasColumnName("tipo");
            e.Property(x => x.XMm).HasColumnName("x_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.YMm).HasColumnName("y_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.LarguraMm).HasColumnName("largura_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.AlturaMm).HasColumnName("altura_mm").HasColumnType("numeric(6,2)");
            e.Property(x => x.PosicaoLivre).HasColumnName("posicao_livre").HasDefaultValue(false);
            e.Property(x => x.CorLivre).HasColumnName("cor_livre").HasDefaultValue(false);
            e.Property(x => x.QuantidadeMaxima).HasColumnName("quantidade_maxima").HasDefaultValue((short)10);
            e.Property(x => x.LimiteCaracteres).HasColumnName("limite_caracteres");
            e.Property(x => x.TamanhoMinMm).HasColumnName("tamanho_min_mm").HasColumnType("numeric(5,2)");
            e.Property(x => x.TamanhoMaxMm).HasColumnName("tamanho_max_mm").HasColumnType("numeric(5,2)");
        });

        m.Entity<Fonte>(e =>
        {
            e.ToTable("fonte");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(60);
            e.HasIndex(x => x.Nome).IsUnique();
            e.Property(x => x.Arquivo).HasColumnName("arquivo");
            e.Property(x => x.Licenca).HasColumnName("licenca").HasMaxLength(80);
        });

        m.Entity<AreaFonte>(e =>
        {
            e.ToTable("area_fonte");
            e.HasKey(x => new { x.AreaId, x.FonteId });
            e.Property(x => x.AreaId).HasColumnName("area_id");
            e.Property(x => x.FonteId).HasColumnName("fonte_id");
            e.HasOne<AreaPersonalizavel>().WithMany().HasForeignKey(x => x.AreaId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne<Fonte>().WithMany().HasForeignKey(x => x.FonteId).OnDelete(DeleteBehavior.NoAction);
        });
    }

    private static void MapearFichaTecnica(ModelBuilder m)
    {
        m.Entity<FichaTecnica>(e =>
        {
            e.ToTable("ficha_tecnica", t =>
            {
                t.HasCheckConstraint("ck_ficha_tecnica_versao", "versao > 0");
                t.HasCheckConstraint("ck_ficha_tecnica_numero", "numero > 0");
            });
            MapearRastro(e);
            e.Property(x => x.ModeloId).HasColumnName("modelo_id");
            e.HasOne<Modelo>().WithMany().HasForeignKey(x => x.ModeloId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Numero).HasColumnName("numero");
            e.Property(x => x.Vigente).HasColumnName("vigente").HasDefaultValue(false);
            e.Property(x => x.Observacao).HasColumnName("observacao");
            e.HasIndex(x => new { x.ModeloId, x.Numero }).IsUnique();
            // Índice único parcial (uma ficha vigente por modelo) criado na migração.
        });

        m.Entity<FichaTecnicaItem>(e =>
        {
            e.ToTable("ficha_tecnica_item", t =>
            {
                t.HasCheckConstraint("ck_ficha_tecnica_item_quantidade", "quantidade > 0");
                t.HasCheckConstraint("ck_ficha_tecnica_item_formula", "formula ~ '^[a-z][a-z0-9_]*$'");
                t.HasCheckConstraint("ck_ficha_tecnica_item_origem", "(origem = 'base' AND opcao_id IS NULL) OR (origem = 'opcao' AND opcao_id IS NOT NULL)");
                t.HasCheckConstraint("ck_ficha_tecnica_item_consumo", "(tipo_consumo = 'fixo' AND quantidade IS NOT NULL AND formula IS NULL) OR (tipo_consumo = 'formula' AND formula IS NOT NULL AND quantidade IS NULL)");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            e.Property(x => x.FichaId).HasColumnName("ficha_id");
            e.HasOne<FichaTecnica>().WithMany().HasForeignKey(x => x.FichaId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.InsumoId).HasColumnName("insumo_id");
            e.HasOne<Insumo>().WithMany().HasForeignKey(x => x.InsumoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.Origem).HasColumnName("origem");
            e.Property(x => x.OpcaoId).HasColumnName("opcao_id");
            e.HasOne<Opcao>().WithMany().HasForeignKey(x => x.OpcaoId).OnDelete(DeleteBehavior.NoAction);
            e.Property(x => x.TipoConsumo).HasColumnName("tipo_consumo");
            e.Property(x => x.Quantidade).HasColumnName("quantidade").HasColumnType("numeric(12,3)");
            e.Property(x => x.Formula).HasColumnName("formula").HasMaxLength(40);
            e.HasIndex(x => x.FichaId).HasDatabaseName("ficha_item_ficha");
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
