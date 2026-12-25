using System;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Arquivos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Como nas outras migrações: o enum é criado em SQL, na ordem do documento.
            migrationBuilder.Sql("CREATE TYPE tipo_arquivo AS ENUM ('foto', 'referencia', 'estampa', 'impressao');");

            migrationBuilder.CreateTable(
                name: "arquivo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<TipoArquivo>(type: "tipo_arquivo", nullable: false),
                    chave = table.Column<string>(type: "text", nullable: false),
                    mime = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    tamanho_bytes = table.Column<long>(type: "bigint", nullable: false),
                    largura_px = table.Column<int>(type: "integer", nullable: true),
                    altura_px = table.Column<int>(type: "integer", nullable: true),
                    excluido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_arquivo", x => x.id);
                    table.CheckConstraint("ck_arquivo_tamanho_bytes", "tamanho_bytes > 0");
                    table.ForeignKey(
                        name: "FK_arquivo_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "item_arquivo",
                columns: table => new
                {
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    arquivo_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_item_arquivo", x => new { x.item_id, x.arquivo_id });
                    table.ForeignKey(
                        name: "FK_item_arquivo_arquivo_arquivo_id",
                        column: x => x.arquivo_id,
                        principalTable: "arquivo",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_item_arquivo_item_versao_item_id",
                        column: x => x.item_id,
                        principalTable: "item_versao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "solicitacao_arquivo",
                columns: table => new
                {
                    solicitacao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    arquivo_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solicitacao_arquivo", x => new { x.solicitacao_id, x.arquivo_id });
                    table.ForeignKey(
                        name: "FK_solicitacao_arquivo_arquivo_arquivo_id",
                        column: x => x.arquivo_id,
                        principalTable: "arquivo",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_solicitacao_arquivo_solicitacao_solicitacao_id",
                        column: x => x.solicitacao_id,
                        principalTable: "solicitacao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "arquivo_usuario",
                table: "arquivo",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "IX_arquivo_chave",
                table: "arquivo",
                column: "chave",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_item_arquivo_arquivo_id",
                table: "item_arquivo",
                column: "arquivo_id");

            migrationBuilder.CreateIndex(
                name: "IX_solicitacao_arquivo_arquivo_id",
                table: "solicitacao_arquivo",
                column: "arquivo_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "item_arquivo");

            migrationBuilder.DropTable(
                name: "solicitacao_arquivo");

            migrationBuilder.DropTable(
                name: "arquivo");

            migrationBuilder.Sql("DROP TYPE tipo_arquivo;");
        }
    }
}
