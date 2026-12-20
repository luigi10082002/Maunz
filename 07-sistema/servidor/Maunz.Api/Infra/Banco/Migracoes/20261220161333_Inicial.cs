using System;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Os tipos enum são criados à mão: a ordem dos rótulos importa e o gerador do EF os ordena por nome.
            migrationBuilder.Sql("CREATE TYPE papel_acesso AS ENUM ('cliente', 'papeleiro', 'estoque', 'financeiro', 'admin');");
            migrationBuilder.Sql("CREATE TYPE acao_auditoria AS ENUM ('criou', 'alterou', 'excluiu');");

            migrationBuilder.CreateTable(
                name: "papelaria",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false, defaultValueSql: "1"),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    telefone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    percentual_sinal = table.Column<decimal>(type: "numeric(5,2)", nullable: false, defaultValue: 50m),
                    dias_retencao_foto = table.Column<short>(type: "smallint", nullable: true),
                    anos_retencao_financeiro = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)5),
                    dias_lembrete_sinal = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)3),
                    versao_termos = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    texto_confirmacao = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_papelaria", x => x.id);
                    table.CheckConstraint("ck_papelaria_anos_retencao_financeiro", "anos_retencao_financeiro > 0");
                    table.CheckConstraint("ck_papelaria_dias_lembrete_sinal", "dias_lembrete_sinal > 0");
                    table.CheckConstraint("ck_papelaria_dias_retencao_foto", "dias_retencao_foto > 0");
                    table.CheckConstraint("ck_papelaria_id", "id = 1");
                    table.CheckConstraint("ck_papelaria_percentual_sinal", "percentual_sinal BETWEEN 0 AND 100");
                    table.CheckConstraint("ck_papelaria_versao_termos", "versao_termos > 0");
                });

            migrationBuilder.CreateTable(
                name: "usuario",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    keycloak_sub = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    telefone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuario", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "auditoria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tabela = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    registro_id = table.Column<Guid>(type: "uuid", nullable: false),
                    acao = table.Column<AcaoAuditoria>(type: "acao_auditoria", nullable: false),
                    alteracoes = table.Column<string>(type: "jsonb", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_auditoria", x => x.id);
                    table.ForeignKey(
                        name: "FK_auditoria_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "usuario_papel",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    papel = table.Column<PapelAcesso>(type: "papel_acesso", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuario_papel", x => new { x.usuario_id, x.papel });
                    table.ForeignKey(
                        name: "FK_usuario_papel_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "auditoria_registro",
                table: "auditoria",
                columns: new[] { "tabela", "registro_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "IX_auditoria_usuario_id",
                table: "auditoria",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "IX_usuario_keycloak_sub",
                table: "usuario",
                column: "keycloak_sub",
                unique: true);

            // O EF não modela índice por expressão: e-mail único sem diferenciar maiúsculas.
            migrationBuilder.Sql("CREATE UNIQUE INDEX usuario_email_unico ON usuario (lower(email));");

            // A auditoria só aceita inclusão: o banco recusa alterar, apagar ou esvaziar a tabela.
            migrationBuilder.Sql("""
                CREATE FUNCTION somente_insercao() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN RAISE EXCEPTION 'A tabela % só aceita inclusão.', TG_TABLE_NAME; END $$;
                """);
            migrationBuilder.Sql("CREATE TRIGGER auditoria_imutavel BEFORE UPDATE OR DELETE ON auditoria FOR EACH ROW EXECUTE FUNCTION somente_insercao();");
            migrationBuilder.Sql("CREATE TRIGGER auditoria_sem_truncate BEFORE TRUNCATE ON auditoria FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auditoria");

            migrationBuilder.DropTable(
                name: "papelaria");

            migrationBuilder.DropTable(
                name: "usuario_papel");

            migrationBuilder.DropTable(
                name: "usuario");

            migrationBuilder.Sql("DROP FUNCTION somente_insercao();");
            migrationBuilder.Sql("DROP TYPE acao_auditoria;");
            migrationBuilder.Sql("DROP TYPE papel_acesso;");
        }
    }
}
