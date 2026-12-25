using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class PrazoESinalDaVersao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_conta_receber_vencimento",
                table: "conta_receber");

            migrationBuilder.AddColumn<decimal>(
                name: "percentual_sinal",
                table: "pedido_versao",
                type: "numeric(5,2)",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "prazo_producao_dias",
                table: "pedido_versao",
                type: "smallint",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_pedido_versao_percentual_sinal",
                table: "pedido_versao",
                sql: "percentual_sinal BETWEEN 0 AND 100");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pedido_versao_prazo_producao_dias",
                table: "pedido_versao",
                sql: "prazo_producao_dias > 0");

            migrationBuilder.AddColumn<string>(
                name: "fuso",
                table: "papelaria",
                type: "character varying(60)",
                maxLength: 60,
                nullable: false,
                defaultValue: "America/Sao_Paulo");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_pedido_versao_percentual_sinal",
                table: "pedido_versao");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pedido_versao_prazo_producao_dias",
                table: "pedido_versao");

            migrationBuilder.DropColumn(
                name: "percentual_sinal",
                table: "pedido_versao");

            migrationBuilder.DropColumn(
                name: "prazo_producao_dias",
                table: "pedido_versao");

            migrationBuilder.AddCheckConstraint(
                name: "ck_conta_receber_vencimento",
                table: "conta_receber",
                sql: "tipo = 'sinal' OR vencimento IS NOT NULL");

            migrationBuilder.DropColumn(
                name: "fuso",
                table: "papelaria");
        }
    }
}
