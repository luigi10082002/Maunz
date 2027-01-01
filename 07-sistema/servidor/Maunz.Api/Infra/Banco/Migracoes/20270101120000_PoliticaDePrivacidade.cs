using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <summary>Texto da política de privacidade da papelaria; vazio é não publicada. Escrita à mão, sem arquivo Designer.</summary>
    [DbContext(typeof(MaunzDbContext))]
    [Migration("20270101120000_PoliticaDePrivacidade")]
    public partial class PoliticaDePrivacidade : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.AddColumn<string>(name: "texto_privacidade", table: "papelaria", type: "text", nullable: false, defaultValue: "");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropColumn(name: "texto_privacidade", table: "papelaria");
    }
}
