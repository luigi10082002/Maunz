using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <summary>Os itens pedidos numa alteração (BUG30); nulo nas solicitações antigas. Escrita à mão, sem arquivo Designer.</summary>
    [DbContext(typeof(MaunzDbContext))]
    [Migration("20270101130000_ItensDaSolicitacao")]
    public partial class ItensDaSolicitacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            migrationBuilder.AddColumn<string>(name: "itens", table: "solicitacao", type: "jsonb", nullable: true);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropColumn(name: "itens", table: "solicitacao");
    }
}
