using System;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <summary>
    /// Separa "apagada no sistema" de "arquivo apagado do armazenamento" (BUG03). As fotos já apagadas perderam o
    /// arquivo antes de o banco gravar, e por isso nascem confirmadas. Escrita à mão, sem arquivo Designer.
    /// </summary>
    [DbContext(typeof(MaunzDbContext))]
    [Migration("20270102200000_ObjetoApagado")]
    public partial class ObjetoApagado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(name: "objeto_apagado_em", table: "arquivo", type: "timestamp with time zone",
                nullable: true);
            migrationBuilder.Sql("UPDATE arquivo SET objeto_apagado_em = excluido_em WHERE excluido_em IS NOT NULL;");
            migrationBuilder.AddCheckConstraint(name: "ck_arquivo_objeto_apagado", table: "arquivo",
                sql: "objeto_apagado_em IS NULL OR excluido_em IS NOT NULL");
            migrationBuilder.CreateIndex(name: "arquivo_objeto_pendente", table: "arquivo", column: "id",
                filter: "excluido_em IS NOT NULL AND objeto_apagado_em IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(name: "arquivo_objeto_pendente", table: "arquivo");
            migrationBuilder.DropCheckConstraint(name: "ck_arquivo_objeto_apagado", table: "arquivo");
            migrationBuilder.DropColumn(name: "objeto_apagado_em", table: "arquivo");
        }
    }
}
