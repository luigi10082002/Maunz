using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class FornecedorPrazoPagamento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "condicao_pagamento",
                table: "fornecedor",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "prazo_entrega_dias",
                table: "fornecedor",
                type: "integer",
                nullable: true);

            migrationBuilder.Sql("ALTER TABLE fornecedor ADD CONSTRAINT ck_fornecedor_prazo CHECK (prazo_entrega_dias >= 0), ADD CONSTRAINT ck_fornecedor_condicao CHECK (trim(condicao_pagamento) <> '');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "condicao_pagamento",
                table: "fornecedor");

            migrationBuilder.DropColumn(
                name: "prazo_entrega_dias",
                table: "fornecedor");
        }
    }
}
