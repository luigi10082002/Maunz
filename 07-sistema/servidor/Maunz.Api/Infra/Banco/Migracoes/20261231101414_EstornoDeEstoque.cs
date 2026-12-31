using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class EstornoDeEstoque : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_movimento_estoque_motivo",
                table: "movimento_estoque");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimento_estoque_estorno",
                table: "movimento_estoque",
                sql: "(tipo::text = 'estorno') = (estorna_id IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimento_estoque_motivo",
                table: "movimento_estoque",
                sql: "tipo::text NOT IN ('saida_manual', 'perda', 'ajuste', 'estorno') OR btrim(coalesce(observacao, '')) <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_movimento_estoque_estorno",
                table: "movimento_estoque");

            migrationBuilder.DropCheckConstraint(
                name: "ck_movimento_estoque_motivo",
                table: "movimento_estoque");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimento_estoque_motivo",
                table: "movimento_estoque",
                sql: "tipo::text NOT IN ('perda', 'ajuste', 'estorno') OR btrim(coalesce(observacao, '')) <> ''");
        }
    }
}
