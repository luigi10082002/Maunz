using System;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Cadastros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // O tipo enum é criado à mão: a ordem dos rótulos importa e o gerador do EF os ordena por nome.
            migrationBuilder.Sql("CREATE TYPE unidade_medida AS ENUM ('un', 'm', 'g', 'kg', 'folha');");

            migrationBuilder.CreateTable(
                name: "cliente",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    telefone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    cpf = table.Column<string>(type: "character varying(11)", maxLength: 11, nullable: true),
                    observacao = table.Column<string>(type: "text", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    excluido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cliente", x => x.id);
                    table.CheckConstraint("ck_cliente_contato", "email IS NOT NULL OR telefone IS NOT NULL");
                    table.CheckConstraint("ck_cliente_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_cliente_usuario_atualizado_por",
                        column: x => x.atualizado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_cliente_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_cliente_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "fornecedor",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    contato = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    telefone = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    observacao = table.Column<string>(type: "text", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    excluido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fornecedor", x => x.id);
                    table.CheckConstraint("ck_fornecedor_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_fornecedor_usuario_atualizado_por",
                        column: x => x.atualizado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_fornecedor_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "insumo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    unidade = table.Column<UnidadeMedida>(type: "unidade_medida", nullable: false),
                    custo_unitario = table.Column<decimal>(type: "numeric(12,4)", nullable: false, defaultValue: 0m),
                    estoque_minimo = table.Column<decimal>(type: "numeric(12,3)", nullable: false, defaultValue: 0m),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    excluido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_insumo", x => x.id);
                    table.CheckConstraint("ck_insumo_custo_unitario", "custo_unitario >= 0");
                    table.CheckConstraint("ck_insumo_estoque_minimo", "estoque_minimo >= 0");
                    table.CheckConstraint("ck_insumo_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_insumo_usuario_atualizado_por",
                        column: x => x.atualizado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_insumo_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "insumo_fornecedor",
                columns: table => new
                {
                    insumo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fornecedor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_fornecedor = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ultimo_custo = table.Column<decimal>(type: "numeric(12,4)", nullable: true),
                    preferido = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_insumo_fornecedor", x => new { x.insumo_id, x.fornecedor_id });
                    table.CheckConstraint("ck_insumo_fornecedor_ultimo_custo", "ultimo_custo >= 0");
                    table.ForeignKey(
                        name: "FK_insumo_fornecedor_fornecedor_fornecedor_id",
                        column: x => x.fornecedor_id,
                        principalTable: "fornecedor",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_insumo_fornecedor_insumo_insumo_id",
                        column: x => x.insumo_id,
                        principalTable: "insumo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cliente_atualizado_por",
                table: "cliente",
                column: "atualizado_por");

            migrationBuilder.CreateIndex(
                name: "IX_cliente_criado_por",
                table: "cliente",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_cliente_usuario_id",
                table: "cliente",
                column: "usuario_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_fornecedor_atualizado_por",
                table: "fornecedor",
                column: "atualizado_por");

            migrationBuilder.CreateIndex(
                name: "IX_fornecedor_criado_por",
                table: "fornecedor",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_insumo_atualizado_por",
                table: "insumo",
                column: "atualizado_por");

            migrationBuilder.CreateIndex(
                name: "IX_insumo_criado_por",
                table: "insumo",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_insumo_fornecedor_fornecedor_id",
                table: "insumo_fornecedor",
                column: "fornecedor_id");

            // O EF não modela índice por expressão nem parcial: unicidade só entre registros ativos, sem diferenciar maiúsculas.
            migrationBuilder.Sql("CREATE UNIQUE INDEX cliente_email_unico ON cliente (lower(email)) WHERE excluido_em IS NULL;");
            // Textos obrigatórios não podem ser só espaços; contato vazio é guardado como nulo (QA do P1).
            migrationBuilder.Sql("ALTER TABLE cliente ADD CONSTRAINT ck_cliente_nome CHECK (trim(nome) <> ''), ADD CONSTRAINT ck_cliente_email CHECK (trim(email) <> ''), ADD CONSTRAINT ck_cliente_telefone CHECK (trim(telefone) <> '');");
            migrationBuilder.Sql("ALTER TABLE fornecedor ADD CONSTRAINT ck_fornecedor_nome CHECK (trim(nome) <> '');");
            migrationBuilder.Sql("ALTER TABLE insumo ADD CONSTRAINT ck_insumo_nome CHECK (trim(nome) <> '');");
            // CPF opcional, guardado só com os 11 números.
            migrationBuilder.Sql("ALTER TABLE cliente ADD CONSTRAINT ck_cliente_cpf CHECK (cpf ~ '^[0-9]{11}$');");
            migrationBuilder.Sql("CREATE UNIQUE INDEX insumo_nome_unico ON insumo (lower(nome)) WHERE excluido_em IS NULL;");
            migrationBuilder.Sql("CREATE UNIQUE INDEX insumo_fornecedor_preferido ON insumo_fornecedor (insumo_id) WHERE preferido;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cliente");

            migrationBuilder.DropTable(
                name: "insumo_fornecedor");

            migrationBuilder.DropTable(
                name: "fornecedor");

            migrationBuilder.DropTable(
                name: "insumo");

            migrationBuilder.Sql("DROP TYPE unidade_medida;");
        }
    }
}
