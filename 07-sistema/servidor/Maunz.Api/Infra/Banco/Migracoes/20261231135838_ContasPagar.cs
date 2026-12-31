using System;
using Maunz.Api.Modulos.Receber.Dominio;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class ContasPagar : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "categoria_despesa",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_categoria_despesa", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "conta_pagar",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    fornecedor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    compra_id = table.Column<Guid>(type: "uuid", nullable: true),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: false),
                    descricao = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    parcela = table.Column<short>(type: "smallint", nullable: false),
                    total_parcelas = table.Column<short>(type: "smallint", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    vencimento = table.Column<DateOnly>(type: "date", nullable: false),
                    cancelada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_conta_pagar", x => x.id);
                    table.CheckConstraint("ck_conta_pagar_parcela", "parcela BETWEEN 1 AND total_parcelas");
                    table.CheckConstraint("ck_conta_pagar_valor", "valor > 0");
                    table.CheckConstraint("ck_conta_pagar_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_conta_pagar_categoria_despesa_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categoria_despesa",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_conta_pagar_compra_compra_id",
                        column: x => x.compra_id,
                        principalTable: "compra",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_conta_pagar_fornecedor_fornecedor_id",
                        column: x => x.fornecedor_id,
                        principalTable: "fornecedor",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_conta_pagar_usuario_atualizado_por",
                        column: x => x.atualizado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_conta_pagar_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "lancamento_caixa",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    data = table.Column<DateOnly>(type: "date", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    descricao = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    categoria_id = table.Column<Guid>(type: "uuid", nullable: true),
                    chave_idempotencia = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    estorna_id = table.Column<Guid>(type: "uuid", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lancamento_caixa", x => x.id);
                    table.CheckConstraint("ck_lancamento_caixa_descricao", "btrim(descricao) <> ''");
                    table.CheckConstraint("ck_lancamento_caixa_valor", "valor <> 0");
                    table.ForeignKey(
                        name: "FK_lancamento_caixa_categoria_despesa_categoria_id",
                        column: x => x.categoria_id,
                        principalTable: "categoria_despesa",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_lancamento_caixa_lancamento_caixa_estorna_id",
                        column: x => x.estorna_id,
                        principalTable: "lancamento_caixa",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_lancamento_caixa_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "pagamento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    conta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    forma = table.Column<FormaRecebimento>(type: "forma_recebimento", nullable: false),
                    pago_em = table.Column<DateOnly>(type: "date", nullable: false),
                    chave_idempotencia = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    estornado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    estornado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    motivo_estorno = table.Column<string>(type: "text", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pagamento", x => x.id);
                    table.CheckConstraint("ck_pagamento_estorno", "(estornado_em IS NULL) = (estornado_por IS NULL)");
                    table.CheckConstraint("ck_pagamento_motivo_estorno", "estornado_em IS NULL OR coalesce(trim(motivo_estorno), '') <> ''");
                    table.CheckConstraint("ck_pagamento_valor", "valor > 0");
                    table.ForeignKey(
                        name: "FK_pagamento_conta_pagar_conta_id",
                        column: x => x.conta_id,
                        principalTable: "conta_pagar",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_pagamento_forma_pagamento_forma",
                        column: x => x.forma,
                        principalTable: "forma_pagamento",
                        principalColumn: "forma");
                    table.ForeignKey(
                        name: "FK_pagamento_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_pagamento_usuario_estornado_por",
                        column: x => x.estornado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "conta_pagar_compra_parcela",
                table: "conta_pagar",
                columns: new[] { "compra_id", "parcela" },
                unique: true,
                filter: "cancelada_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "conta_pagar_vencimento",
                table: "conta_pagar",
                column: "vencimento",
                filter: "cancelada_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_conta_pagar_atualizado_por",
                table: "conta_pagar",
                column: "atualizado_por");

            migrationBuilder.CreateIndex(
                name: "IX_conta_pagar_categoria_id",
                table: "conta_pagar",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "IX_conta_pagar_criado_por",
                table: "conta_pagar",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_conta_pagar_fornecedor_id",
                table: "conta_pagar",
                column: "fornecedor_id");

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_caixa_categoria_id",
                table: "lancamento_caixa",
                column: "categoria_id");

            migrationBuilder.CreateIndex(
                name: "IX_lancamento_caixa_criado_por",
                table: "lancamento_caixa",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "lancamento_caixa_chave_unica",
                table: "lancamento_caixa",
                column: "chave_idempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "lancamento_caixa_data",
                table: "lancamento_caixa",
                column: "data");

            migrationBuilder.CreateIndex(
                name: "lancamento_caixa_estorno_unico",
                table: "lancamento_caixa",
                column: "estorna_id",
                unique: true,
                filter: "estorna_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_pagamento_criado_por",
                table: "pagamento",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_pagamento_estornado_por",
                table: "pagamento",
                column: "estornado_por");

            migrationBuilder.CreateIndex(
                name: "IX_pagamento_forma",
                table: "pagamento",
                column: "forma");

            migrationBuilder.CreateIndex(
                name: "pagamento_chave_unica",
                table: "pagamento",
                column: "chave_idempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "pagamento_conta",
                table: "pagamento",
                column: "conta_id");

            migrationBuilder.CreateIndex(
                name: "pagamento_data",
                table: "pagamento",
                column: "pago_em");

            migrationBuilder.Sql("CREATE UNIQUE INDEX categoria_despesa_nome_unico ON categoria_despesa (lower(nome)) WHERE ativo;");
            // A categoria das contas geradas pelas compras (RN90); as demais a papelaria cadastra.
            migrationBuilder.Sql("INSERT INTO categoria_despesa (id, nome) VALUES ('0192a000-0000-7000-8000-000000000001', 'Compras');");

            // RN91: como o recebimento, o pagamento não se apaga; o único UPDATE aceito é preencher o estorno, uma vez.
            migrationBuilder.Sql("""
                CREATE FUNCTION pagamento_so_estorno() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'UPDATE' THEN
                        IF OLD.estornado_em IS NULL AND NEW.estornado_em IS NOT NULL
                            AND to_jsonb(NEW) - '{estornado_em,estornado_por,motivo_estorno}'::text[]
                              = to_jsonb(OLD) - '{estornado_em,estornado_por,motivo_estorno}'::text[] THEN
                            RETURN NEW;
                        END IF;
                    END IF;
                    RAISE EXCEPTION 'O pagamento não muda nem se apaga: só se estorna, uma vez.';
                END $$;
                """);
            migrationBuilder.Sql("CREATE TRIGGER pagamento_imutavel BEFORE UPDATE OR DELETE ON pagamento FOR EACH ROW EXECUTE FUNCTION pagamento_so_estorno();");
            migrationBuilder.Sql("CREATE TRIGGER pagamento_sem_truncate BEFORE TRUNCATE ON pagamento FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();");
            migrationBuilder.Sql("CREATE TRIGGER lancamento_caixa_imutavel BEFORE UPDATE OR DELETE ON lancamento_caixa FOR EACH ROW EXECUTE FUNCTION somente_insercao();");
            migrationBuilder.Sql("CREATE TRIGGER lancamento_caixa_sem_truncate BEFORE TRUNCATE ON lancamento_caixa FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lancamento_caixa");

            migrationBuilder.DropTable(
                name: "pagamento");

            migrationBuilder.DropTable(
                name: "conta_pagar");

            migrationBuilder.DropTable(
                name: "categoria_despesa");

            migrationBuilder.Sql("DROP FUNCTION pagamento_so_estorno();");
        }
    }
}
