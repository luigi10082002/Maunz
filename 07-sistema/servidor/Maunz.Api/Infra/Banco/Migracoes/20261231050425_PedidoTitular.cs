using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class PedidoTitular : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "pedido_titular",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "text", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false, defaultValue: "pendente"),
                    motivo = table.Column<string>(type: "text", nullable: true),
                    pedido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atendido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    atendido_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pedido_titular", x => x.id);
                    table.CheckConstraint("ck_pedido_titular_status", "status IN ('pendente', 'concluido', 'recusado')");
                    table.CheckConstraint("ck_pedido_titular_tipo", "tipo IN ('copia', 'exclusao')");
                    table.ForeignKey(
                        name: "FK_pedido_titular_cliente_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "cliente",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_pedido_titular_usuario_atendido_por",
                        column: x => x.atendido_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_pedido_titular_atendido_por",
                table: "pedido_titular",
                column: "atendido_por");

            migrationBuilder.CreateIndex(
                name: "pedido_titular_pendente_unico",
                table: "pedido_titular",
                columns: new[] { "cliente_id", "tipo" },
                unique: true,
                filter: "status = 'pendente'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pedido_titular");
        }
    }
}
