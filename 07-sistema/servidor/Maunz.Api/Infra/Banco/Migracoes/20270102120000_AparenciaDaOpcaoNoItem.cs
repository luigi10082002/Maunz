using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <summary>
    /// A aparência da opção copiada no item (BUG28). Sem preenchimento: nulo é pedido anterior à cópia.
    /// Escrita à mão, sem arquivo Designer.
    /// </summary>
    [DbContext(typeof(MaunzDbContext))]
    [Migration("20270102120000_AparenciaDaOpcaoNoItem")]
    public partial class AparenciaDaOpcaoNoItem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(name: "valor", table: "item_opcao", type: "jsonb", nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "valor", table: "item_opcao");
        }
    }
}
