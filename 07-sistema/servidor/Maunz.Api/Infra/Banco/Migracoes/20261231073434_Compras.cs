using System;
using Maunz.Api.Modulos.Compras.Dominio;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Compras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("CREATE TYPE status_compra AS ENUM ('rascunho', 'enviada', 'recebida_parcial', 'recebida', 'cancelada');");
            migrationBuilder.Sql("CREATE TYPE tipo_movimento AS ENUM ('entrada_compra');");

            migrationBuilder.AddColumn<decimal>(
                name: "quantidade_por_embalagem",
                table: "insumo_fornecedor",
                type: "numeric(12,3)",
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.CreateTable(
                name: "compra",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    numero = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    fornecedor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<StatusCompra>(type: "status_compra", nullable: false, defaultValue: StatusCompra.Rascunho),
                    previsao = table.Column<DateOnly>(type: "date", nullable: true),
                    observacao = table.Column<string>(type: "text", nullable: true),
                    enviada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compra", x => x.id);
                    table.CheckConstraint("ck_compra_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_compra_fornecedor_fornecedor_id",
                        column: x => x.fornecedor_id,
                        principalTable: "fornecedor",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_compra_usuario_atualizado_por",
                        column: x => x.atualizado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_compra_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "compra_item",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    compra_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insumo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    embalagens = table.Column<decimal>(type: "numeric(12,3)", nullable: false),
                    quantidade_por_embalagem = table.Column<decimal>(type: "numeric(12,3)", nullable: false),
                    quantidade_total = table.Column<decimal>(type: "numeric(12,3)", nullable: false),
                    preco_total = table.Column<decimal>(type: "numeric(12,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compra_item", x => x.id);
                    table.CheckConstraint("ck_compra_item_embalagens", "embalagens > 0");
                    table.CheckConstraint("ck_compra_item_preco_total", "preco_total >= 0");
                    table.CheckConstraint("ck_compra_item_quantidade_por_embalagem", "quantidade_por_embalagem > 0");
                    table.CheckConstraint("ck_compra_item_quantidade_total", "quantidade_total > 0");
                    table.ForeignKey(
                        name: "FK_compra_item_compra_compra_id",
                        column: x => x.compra_id,
                        principalTable: "compra",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_compra_item_insumo_insumo_id",
                        column: x => x.insumo_id,
                        principalTable: "insumo",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "compra_recebimento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    compra_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recebido_em = table.Column<DateOnly>(type: "date", nullable: false),
                    chave_idempotencia = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compra_recebimento", x => x.id);
                    table.ForeignKey(
                        name: "FK_compra_recebimento_compra_compra_id",
                        column: x => x.compra_id,
                        principalTable: "compra",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_compra_recebimento_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "compra_item_pedido",
                columns: table => new
                {
                    compra_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantidade = table.Column<decimal>(type: "numeric(12,3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_compra_item_pedido", x => new { x.compra_item_id, x.pedido_id });
                    table.CheckConstraint("ck_compra_item_pedido_quantidade", "quantidade > 0");
                    table.ForeignKey(
                        name: "FK_compra_item_pedido_compra_item_compra_item_id",
                        column: x => x.compra_item_id,
                        principalTable: "compra_item",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_compra_item_pedido_pedido_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "movimento_estoque",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    insumo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<TipoMovimento>(type: "tipo_movimento", nullable: false),
                    quantidade = table.Column<decimal>(type: "numeric(12,3)", nullable: false),
                    custo_unitario = table.Column<decimal>(type: "numeric(12,4)", nullable: false),
                    compra_recebimento_id = table.Column<Guid>(type: "uuid", nullable: true),
                    compra_item_id = table.Column<Guid>(type: "uuid", nullable: true),
                    observacao = table.Column<string>(type: "text", nullable: true),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_movimento_estoque", x => x.id);
                    table.CheckConstraint("ck_movimento_estoque_custo_unitario", "custo_unitario >= 0");
                    table.CheckConstraint("ck_movimento_estoque_quantidade", "quantidade <> 0");
                    table.ForeignKey(
                        name: "FK_movimento_estoque_compra_item_compra_item_id",
                        column: x => x.compra_item_id,
                        principalTable: "compra_item",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_movimento_estoque_compra_recebimento_compra_recebimento_id",
                        column: x => x.compra_recebimento_id,
                        principalTable: "compra_recebimento",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_movimento_estoque_insumo_insumo_id",
                        column: x => x.insumo_id,
                        principalTable: "insumo",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_movimento_estoque_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_insumo_fornecedor_quantidade_por_embalagem",
                table: "insumo_fornecedor",
                sql: "quantidade_por_embalagem > 0");

            migrationBuilder.CreateIndex(
                name: "compra_fornecedor",
                table: "compra",
                column: "fornecedor_id");

            migrationBuilder.CreateIndex(
                name: "compra_status",
                table: "compra",
                columns: new[] { "status", "previsao" });

            migrationBuilder.CreateIndex(
                name: "IX_compra_atualizado_por",
                table: "compra",
                column: "atualizado_por");

            migrationBuilder.CreateIndex(
                name: "IX_compra_criado_por",
                table: "compra",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_compra_numero",
                table: "compra",
                column: "numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_compra_item_compra_id_insumo_id",
                table: "compra_item",
                columns: new[] { "compra_id", "insumo_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_compra_item_insumo_id",
                table: "compra_item",
                column: "insumo_id");

            migrationBuilder.CreateIndex(
                name: "IX_compra_item_pedido_pedido_id",
                table: "compra_item_pedido",
                column: "pedido_id");

            migrationBuilder.CreateIndex(
                name: "compra_recebimento_chave_unica",
                table: "compra_recebimento",
                column: "chave_idempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_compra_recebimento_compra_id",
                table: "compra_recebimento",
                column: "compra_id");

            migrationBuilder.CreateIndex(
                name: "IX_compra_recebimento_criado_por",
                table: "compra_recebimento",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_movimento_estoque_compra_item_id",
                table: "movimento_estoque",
                column: "compra_item_id");

            migrationBuilder.CreateIndex(
                name: "IX_movimento_estoque_criado_por",
                table: "movimento_estoque",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "movimento_estoque_insumo",
                table: "movimento_estoque",
                columns: new[] { "insumo_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "movimento_estoque_recebimento_item",
                table: "movimento_estoque",
                columns: new[] { "compra_recebimento_id", "compra_item_id" },
                unique: true);

            // O livro de estoque só aceita inclusão; a função nasce na migração Inicial.
            migrationBuilder.Sql("CREATE TRIGGER movimento_estoque_imutavel BEFORE UPDATE OR DELETE ON movimento_estoque FOR EACH ROW EXECUTE FUNCTION somente_insercao();");
            migrationBuilder.Sql("CREATE TRIGGER movimento_estoque_sem_truncate BEFORE TRUNCATE ON movimento_estoque FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "compra_item_pedido");

            migrationBuilder.DropTable(
                name: "movimento_estoque");

            migrationBuilder.DropTable(
                name: "compra_item");

            migrationBuilder.DropTable(
                name: "compra_recebimento");

            migrationBuilder.DropTable(
                name: "compra");

            migrationBuilder.DropCheckConstraint(
                name: "ck_insumo_fornecedor_quantidade_por_embalagem",
                table: "insumo_fornecedor");

            migrationBuilder.DropColumn(
                name: "quantidade_por_embalagem",
                table: "insumo_fornecedor");

            migrationBuilder.Sql("DROP TYPE status_compra;");
            migrationBuilder.Sql("DROP TYPE tipo_movimento;");
        }
    }
}
