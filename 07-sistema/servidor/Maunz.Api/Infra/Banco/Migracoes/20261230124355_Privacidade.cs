using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Privacidade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<short>(
                name: "dias_retencao_foto",
                table: "papelaria",
                type: "smallint",
                nullable: true,
                defaultValue: (short)90,
                oldClrType: typeof(short),
                oldType: "smallint",
                oldNullable: true);

            // RN64: a linha que já existia estava sem prazo. O Down não esvazia: não dá para saber o que foi escolhido depois.
            migrationBuilder.Sql("UPDATE papelaria SET dias_retencao_foto = 90 WHERE dias_retencao_foto IS NULL;");

            migrationBuilder.AddColumn<string>(
                name: "erro_exclusao",
                table: "arquivo",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<short>(
                name: "tentativas_exclusao",
                table: "arquivo",
                type: "smallint",
                nullable: false,
                defaultValue: (short)0);

            migrationBuilder.CreateIndex(
                name: "arquivo_a_excluir",
                table: "arquivo",
                column: "criado_em",
                filter: "excluido_em IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_arquivo_tentativas_exclusao",
                table: "arquivo",
                sql: "tentativas_exclusao >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "arquivo_a_excluir",
                table: "arquivo");

            migrationBuilder.DropCheckConstraint(
                name: "ck_arquivo_tentativas_exclusao",
                table: "arquivo");

            migrationBuilder.DropColumn(
                name: "erro_exclusao",
                table: "arquivo");

            migrationBuilder.DropColumn(
                name: "tentativas_exclusao",
                table: "arquivo");

            migrationBuilder.AlterColumn<short>(
                name: "dias_retencao_foto",
                table: "papelaria",
                type: "smallint",
                nullable: true,
                oldClrType: typeof(short),
                oldType: "smallint",
                oldNullable: true,
                oldDefaultValue: (short)90);
        }
    }
}
