using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Producao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<short>(
                name: "prioridade",
                table: "pedido",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.AddColumn<Guid>(
                name: "item_id",
                table: "movimento_estoque",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "pedido_fila",
                table: "pedido",
                columns: new[] { "status", "prioridade", "entrega_prevista" },
                descending: new[] { false, true, false },
                filter: "status IN ('sinal_pago', 'em_producao', 'pronto')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pedido_prioridade",
                table: "pedido",
                sql: "prioridade BETWEEN 0 AND 9");

            migrationBuilder.CreateIndex(
                name: "movimento_estoque_baixa_unica",
                table: "movimento_estoque",
                columns: new[] { "item_id", "insumo_id" },
                unique: true,
                filter: "item_id IS NOT NULL AND estorna_id IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimento_estoque_item",
                table: "movimento_estoque",
                sql: "(tipo::text = 'saida_producao') = (item_id IS NOT NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_movimento_estoque_item_versao_item_id",
                table: "movimento_estoque",
                column: "item_id",
                principalTable: "item_versao",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_movimento_estoque_item_versao_item_id",
                table: "movimento_estoque");

            migrationBuilder.DropIndex(
                name: "pedido_fila",
                table: "pedido");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pedido_prioridade",
                table: "pedido");

            migrationBuilder.DropIndex(
                name: "movimento_estoque_baixa_unica",
                table: "movimento_estoque");

            migrationBuilder.DropCheckConstraint(
                name: "ck_movimento_estoque_item",
                table: "movimento_estoque");

            migrationBuilder.DropColumn(
                name: "prioridade",
                table: "pedido");

            migrationBuilder.DropColumn(
                name: "item_id",
                table: "movimento_estoque");
        }
    }
}
