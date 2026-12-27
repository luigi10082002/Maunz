using System;
using Maunz.Api.Modulos.Receber.Dominio;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class ContasReceber : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Como nas outras migrações: os enums são criados em SQL, na ordem do documento.
            migrationBuilder.Sql("CREATE TYPE forma_recebimento AS ENUM ('pix', 'dinheiro', 'cartao_debito', 'cartao_credito', 'transferencia', 'outra');");
            migrationBuilder.Sql("CREATE TYPE causa_devolucao AS ENUM ('desistencia_antes_compra', 'desistencia_depois_compra', 'excedente');");

            migrationBuilder.AddColumn<string>(
                name: "texto_termos",
                table: "papelaria",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "forma_pagamento",
                columns: table => new
                {
                    forma = table.Column<FormaRecebimento>(type: "forma_recebimento", nullable: false),
                    nome = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    maximo_parcelas = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_forma_pagamento", x => x.forma);
                    table.CheckConstraint("ck_forma_pagamento_maximo_parcelas", "maximo_parcelas BETWEEN 1 AND 24");
                    table.CheckConstraint("ck_forma_pagamento_parcelamento", "maximo_parcelas = 1 OR forma = 'cartao_credito'");
                });

            migrationBuilder.CreateTable(
                name: "devolucao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    forma = table.Column<FormaRecebimento>(type: "forma_recebimento", nullable: false),
                    devolvido_em = table.Column<DateOnly>(type: "date", nullable: false),
                    causa = table.Column<CausaDevolucao>(type: "causa_devolucao", nullable: false),
                    custo_retido = table.Column<decimal>(type: "numeric(12,2)", nullable: false, defaultValue: 0m),
                    motivo = table.Column<string>(type: "text", nullable: false),
                    chave_idempotencia = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_devolucao", x => x.id);
                    table.CheckConstraint("ck_devolucao_causa_custo", "causa = 'desistencia_depois_compra' OR custo_retido = 0");
                    table.CheckConstraint("ck_devolucao_custo_retido", "custo_retido >= 0");
                    table.CheckConstraint("ck_devolucao_valor", "valor > 0");
                    table.ForeignKey(
                        name: "FK_devolucao_forma_pagamento_forma",
                        column: x => x.forma,
                        principalTable: "forma_pagamento",
                        principalColumn: "forma");
                    table.ForeignKey(
                        name: "FK_devolucao_pedido_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_devolucao_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "recebimento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    forma = table.Column<FormaRecebimento>(type: "forma_recebimento", nullable: false),
                    parcelas = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    recebido_em = table.Column<DateOnly>(type: "date", nullable: false),
                    chave_idempotencia = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    estornado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    estornado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    motivo_estorno = table.Column<string>(type: "text", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recebimento", x => x.id);
                    table.CheckConstraint("ck_recebimento_estorno", "(estornado_em IS NULL) = (estornado_por IS NULL)");
                    table.CheckConstraint("ck_recebimento_motivo_estorno", "estornado_em IS NULL OR coalesce(trim(motivo_estorno), '') <> ''");
                    table.CheckConstraint("ck_recebimento_parcelamento", "parcelas = 1 OR forma = 'cartao_credito'");
                    table.CheckConstraint("ck_recebimento_parcelas", "parcelas BETWEEN 1 AND 24");
                    table.CheckConstraint("ck_recebimento_valor", "valor > 0");
                    table.ForeignKey(
                        name: "FK_recebimento_conta_receber_conta_id",
                        column: x => x.conta_id,
                        principalTable: "conta_receber",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_recebimento_forma_pagamento_forma",
                        column: x => x.forma,
                        principalTable: "forma_pagamento",
                        principalColumn: "forma");
                    table.ForeignKey(
                        name: "FK_recebimento_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_recebimento_usuario_estornado_por",
                        column: x => x.estornado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "devolucao_chave_unica",
                table: "devolucao",
                column: "chave_idempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "devolucao_pedido",
                table: "devolucao",
                column: "pedido_id");

            migrationBuilder.CreateIndex(
                name: "IX_devolucao_criado_por",
                table: "devolucao",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_devolucao_forma",
                table: "devolucao",
                column: "forma");

            migrationBuilder.CreateIndex(
                name: "IX_recebimento_criado_por",
                table: "recebimento",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_recebimento_estornado_por",
                table: "recebimento",
                column: "estornado_por");

            migrationBuilder.CreateIndex(
                name: "IX_recebimento_forma",
                table: "recebimento",
                column: "forma");

            migrationBuilder.CreateIndex(
                name: "recebimento_chave_unica",
                table: "recebimento",
                column: "chave_idempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "recebimento_conta",
                table: "recebimento",
                column: "conta_id");

            migrationBuilder.CreateIndex(
                name: "recebimento_data",
                table: "recebimento",
                column: "recebido_em");

            // Formas aceitas. Nascem ativas e sem parcelamento; a papelaria ajusta.
            migrationBuilder.Sql("""
                INSERT INTO forma_pagamento (forma, nome) VALUES
                    ('pix', 'Pix'), ('dinheiro', 'Dinheiro'), ('cartao_debito', 'Cartão de débito'),
                    ('cartao_credito', 'Cartão de crédito'), ('transferencia', 'Transferência'), ('outra', 'Outra');
                """);

            // RN12: o recebimento não se apaga; o único UPDATE aceito é preencher o estorno, uma vez.
            migrationBuilder.Sql("""
                CREATE FUNCTION recebimento_so_estorno() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'UPDATE' THEN
                        IF OLD.estornado_em IS NULL AND NEW.estornado_em IS NOT NULL
                            AND to_jsonb(NEW) - '{estornado_em,estornado_por,motivo_estorno}'::text[]
                              = to_jsonb(OLD) - '{estornado_em,estornado_por,motivo_estorno}'::text[] THEN
                            RETURN NEW;
                        END IF;
                    END IF;
                    RAISE EXCEPTION 'O recebimento não muda nem se apaga: só se estorna, uma vez.';
                END $$;
                """);
            migrationBuilder.Sql("CREATE TRIGGER recebimento_imutavel BEFORE UPDATE OR DELETE ON recebimento FOR EACH ROW EXECUTE FUNCTION recebimento_so_estorno();");
            migrationBuilder.Sql("CREATE TRIGGER recebimento_sem_truncate BEFORE TRUNCATE ON recebimento FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();");
            migrationBuilder.Sql("CREATE TRIGGER devolucao_imutavel BEFORE UPDATE OR DELETE ON devolucao FOR EACH ROW EXECUTE FUNCTION somente_insercao();");
            migrationBuilder.Sql("CREATE TRIGGER devolucao_sem_truncate BEFORE TRUNCATE ON devolucao FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();");

            // RN70: pedido sem sinal que ficou em "Aguardando sinal" não tem como sair; passa a "Sinal pago", com histórico.
            migrationBuilder.Sql("""
                WITH mudados AS (
                    UPDATE pedido p SET status = 'sinal_pago', versao = p.versao + 1, atualizado_em = now()
                    FROM pedido_versao v
                    WHERE v.id = p.versao_vigente_id AND v.percentual_sinal = 0 AND p.status = 'aguardando_sinal'
                    RETURNING p.id)
                INSERT INTO historico_status (pedido_id, de, para, observacao)
                SELECT id, 'aguardando_sinal', 'sinal_pago', 'Pedido sem sinal: passou a "Sinal pago" na atualização do sistema.' FROM mudados;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Desfaz a passagem a "Sinal pago" do Up nos pedidos que não andaram depois; o histórico só aceita inclusão.
            migrationBuilder.Sql("""
                WITH ultimos AS (
                    SELECT DISTINCT ON (pedido_id) pedido_id, observacao FROM historico_status ORDER BY pedido_id, criado_em DESC, id DESC),
                mudados AS (
                    UPDATE pedido p SET status = 'aguardando_sinal', versao = p.versao + 1, atualizado_em = now()
                    FROM ultimos u
                    WHERE u.pedido_id = p.id AND p.status = 'sinal_pago'
                      AND u.observacao = 'Pedido sem sinal: passou a "Sinal pago" na atualização do sistema.'
                    RETURNING p.id)
                INSERT INTO historico_status (pedido_id, de, para, observacao)
                SELECT id, 'sinal_pago', 'aguardando_sinal', 'Atualização do sistema desfeita: o pedido voltou a "Aguardando sinal".' FROM mudados;
                """);

            migrationBuilder.DropTable(
                name: "devolucao");

            migrationBuilder.DropTable(
                name: "recebimento");

            migrationBuilder.DropTable(
                name: "forma_pagamento");

            migrationBuilder.DropColumn(
                name: "texto_termos",
                table: "papelaria");

            migrationBuilder.Sql("DROP FUNCTION recebimento_so_estorno();");
            migrationBuilder.Sql("DROP TYPE causa_devolucao;");
            migrationBuilder.Sql("DROP TYPE forma_recebimento;");
        }
    }
}
