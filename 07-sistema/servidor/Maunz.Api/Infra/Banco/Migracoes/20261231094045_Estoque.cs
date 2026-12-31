using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Estoque : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ADD VALUE vale dentro da transação, desde que o valor novo não seja usado nela (os CHECKs comparam o texto).
            foreach (var tipo in new[] { "saida_manual", "perda", "sobra", "ajuste", "estorno", "saida_producao" })
                migrationBuilder.Sql($"ALTER TYPE tipo_movimento ADD VALUE IF NOT EXISTS '{tipo}';");

            migrationBuilder.AddColumn<string>(
                name: "chave_idempotencia",
                table: "movimento_estoque",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "estorna_id",
                table: "movimento_estoque",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "inventario_id",
                table: "movimento_estoque",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "inventario",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    contado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    observacao = table.Column<string>(type: "text", nullable: true),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    chave = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventario", x => x.id);
                    table.ForeignKey(
                        name: "FK_inventario_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "inventario_item",
                columns: table => new
                {
                    inventario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insumo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    saldo_sistema = table.Column<decimal>(type: "numeric(12,3)", nullable: false),
                    contado = table.Column<decimal>(type: "numeric(12,3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inventario_item", x => new { x.inventario_id, x.insumo_id });
                    table.CheckConstraint("ck_inventario_item_contado", "contado >= 0");
                    table.ForeignKey(
                        name: "FK_inventario_item_insumo_insumo_id",
                        column: x => x.insumo_id,
                        principalTable: "insumo",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_inventario_item_inventario_inventario_id",
                        column: x => x.inventario_id,
                        principalTable: "inventario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_movimento_estoque_inventario_id",
                table: "movimento_estoque",
                column: "inventario_id");

            migrationBuilder.CreateIndex(
                name: "movimento_estoque_chave_unica",
                table: "movimento_estoque",
                column: "chave_idempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "movimento_estoque_estorno_unico",
                table: "movimento_estoque",
                column: "estorna_id",
                unique: true,
                filter: "estorna_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "movimento_estoque_saldo",
                table: "movimento_estoque",
                column: "insumo_id")
                .Annotation("Npgsql:IndexInclude", new[] { "quantidade" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimento_estoque_motivo",
                table: "movimento_estoque",
                sql: "tipo::text NOT IN ('perda', 'ajuste', 'estorno') OR btrim(coalesce(observacao, '')) <> ''");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimento_estoque_sinal",
                table: "movimento_estoque",
                sql: "CASE WHEN tipo::text IN ('entrada_compra', 'sobra') THEN quantidade > 0 WHEN tipo::text IN ('saida_manual', 'perda', 'saida_producao') THEN quantidade < 0 ELSE true END");

            migrationBuilder.CreateIndex(
                name: "inventario_chave_unica",
                table: "inventario",
                column: "chave",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_inventario_criado_por",
                table: "inventario",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_inventario_item_insumo_id",
                table: "inventario_item",
                column: "insumo_id");

            migrationBuilder.AddForeignKey(
                name: "FK_movimento_estoque_inventario_inventario_id",
                table: "movimento_estoque",
                column: "inventario_id",
                principalTable: "inventario",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_movimento_estoque_movimento_estoque_estorna_id",
                table: "movimento_estoque",
                column: "estorna_id",
                principalTable: "movimento_estoque",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_movimento_estoque_inventario_inventario_id",
                table: "movimento_estoque");

            migrationBuilder.DropForeignKey(
                name: "FK_movimento_estoque_movimento_estoque_estorna_id",
                table: "movimento_estoque");

            migrationBuilder.DropTable(
                name: "inventario_item");

            migrationBuilder.DropTable(
                name: "inventario");

            migrationBuilder.DropIndex(
                name: "IX_movimento_estoque_inventario_id",
                table: "movimento_estoque");

            migrationBuilder.DropIndex(
                name: "movimento_estoque_chave_unica",
                table: "movimento_estoque");

            migrationBuilder.DropIndex(
                name: "movimento_estoque_estorno_unico",
                table: "movimento_estoque");

            migrationBuilder.DropIndex(
                name: "movimento_estoque_saldo",
                table: "movimento_estoque");

            migrationBuilder.DropCheckConstraint(
                name: "ck_movimento_estoque_motivo",
                table: "movimento_estoque");

            migrationBuilder.DropCheckConstraint(
                name: "ck_movimento_estoque_sinal",
                table: "movimento_estoque");

            migrationBuilder.DropColumn(
                name: "chave_idempotencia",
                table: "movimento_estoque");

            migrationBuilder.DropColumn(
                name: "estorna_id",
                table: "movimento_estoque");

            migrationBuilder.DropColumn(
                name: "inventario_id",
                table: "movimento_estoque");

            // O PostgreSQL não tira valor de enum: o tipo é recriado. Com movimento de tipo novo a conversão falha, e nada se perde.
            migrationBuilder.Sql("ALTER TYPE tipo_movimento RENAME TO tipo_movimento_antigo;");
            migrationBuilder.Sql("CREATE TYPE tipo_movimento AS ENUM ('entrada_compra');");
            migrationBuilder.Sql("ALTER TABLE movimento_estoque ALTER COLUMN tipo TYPE tipo_movimento USING tipo::text::tipo_movimento;");
            migrationBuilder.Sql("DROP TYPE tipo_movimento_antigo;");
        }
    }
}
