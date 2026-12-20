using System;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Catalogo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Os tipos enum são criados à mão: a ordem dos rótulos importa e o gerador do EF os ordena por nome.
            migrationBuilder.Sql("CREATE TYPE permissao_parte AS ENUM ('fixa', 'lista', 'livre');");
            migrationBuilder.Sql("CREATE TYPE face_peca AS ENUM ('frente', 'verso');");
            migrationBuilder.Sql("CREATE TYPE tipo_area AS ENUM ('texto', 'imagem');");
            migrationBuilder.Sql("CREATE TYPE origem_consumo AS ENUM ('base', 'opcao');");
            migrationBuilder.Sql("CREATE TYPE tipo_consumo AS ENUM ('fixo', 'formula');");

            migrationBuilder.CreateTable(
                name: "fonte",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    arquivo = table.Column<string>(type: "text", nullable: false),
                    licenca = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fonte", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "papel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    gramatura = table.Column<short>(type: "smallint", nullable: false),
                    espessura_folha_mm = table.Column<decimal>(type: "numeric(5,3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_papel", x => x.id);
                    table.CheckConstraint("ck_papel_espessura_folha_mm", "espessura_folha_mm > 0");
                    table.CheckConstraint("ck_papel_gramatura", "gramatura > 0");
                });

            migrationBuilder.CreateTable(
                name: "modelo",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    papel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    descricao = table.Column<string>(type: "text", nullable: true),
                    tipo_peca = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "caderno"),
                    encadernacao = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "wire-o"),
                    largura_capa_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    altura_capa_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    largura_miolo_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    altura_miolo_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    folhas = table.Column<short>(type: "smallint", nullable: false),
                    espessura_capa_mm = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    maximo_furos = table.Column<short>(type: "smallint", nullable: false),
                    lado_furo_mm = table.Column<decimal>(type: "numeric(4,2)", nullable: false),
                    espaco_furos_mm = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    margem_vertical_mm = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    margem_furo_mm = table.Column<decimal>(type: "numeric(4,2)", nullable: false),
                    comprimento_wireo_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    sobra_dobra_mm = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    preco_base = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    prazo_dias_uteis = table.Column<short>(type: "smallint", nullable: true),
                    publicado = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    excluido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_modelo", x => x.id);
                    table.CheckConstraint("ck_modelo_altura_capa_mm", "altura_capa_mm > 0");
                    table.CheckConstraint("ck_modelo_altura_miolo_mm", "altura_miolo_mm > 0");
                    table.CheckConstraint("ck_modelo_comprimento_wireo_mm", "comprimento_wireo_mm > 0");
                    table.CheckConstraint("ck_modelo_espaco_furos_mm", "espaco_furos_mm > 0");
                    table.CheckConstraint("ck_modelo_espessura_capa_mm", "espessura_capa_mm > 0");
                    table.CheckConstraint("ck_modelo_folhas", "folhas > 0");
                    table.CheckConstraint("ck_modelo_lado_furo_mm", "lado_furo_mm > 0");
                    table.CheckConstraint("ck_modelo_largura_capa_mm", "largura_capa_mm > 0");
                    table.CheckConstraint("ck_modelo_largura_miolo_mm", "largura_miolo_mm > 0");
                    table.CheckConstraint("ck_modelo_margem_furo_mm", "margem_furo_mm > 0");
                    table.CheckConstraint("ck_modelo_margem_vertical_mm", "margem_vertical_mm >= 0");
                    table.CheckConstraint("ck_modelo_maximo_furos", "maximo_furos > 0");
                    table.CheckConstraint("ck_modelo_prazo_dias_uteis", "prazo_dias_uteis > 0");
                    table.CheckConstraint("ck_modelo_preco_base", "preco_base >= 0");
                    table.CheckConstraint("ck_modelo_sobra_dobra_mm", "sobra_dobra_mm >= 0");
                    table.CheckConstraint("ck_modelo_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_modelo_papel_papel_id",
                        column: x => x.papel_id,
                        principalTable: "papel",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_modelo_usuario_atualizado_por",
                        column: x => x.atualizado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_modelo_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "ficha_tecnica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    modelo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<short>(type: "smallint", nullable: false),
                    vigente = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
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
                    table.PrimaryKey("PK_ficha_tecnica", x => x.id);
                    table.CheckConstraint("ck_ficha_tecnica_numero", "numero > 0");
                    table.CheckConstraint("ck_ficha_tecnica_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_ficha_tecnica_modelo_modelo_id",
                        column: x => x.modelo_id,
                        principalTable: "modelo",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_ficha_tecnica_usuario_atualizado_por",
                        column: x => x.atualizado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_ficha_tecnica_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "parte",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    modelo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    permissao = table.Column<PermissaoParte>(type: "permissao_parte", nullable: false, defaultValue: PermissaoParte.Fixa),
                    obrigatoria = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ordem = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_parte", x => x.id);
                    table.ForeignKey(
                        name: "FK_parte_modelo_modelo_id",
                        column: x => x.modelo_id,
                        principalTable: "modelo",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "area_personalizavel",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    parte_id = table.Column<Guid>(type: "uuid", nullable: false),
                    face = table.Column<FacePeca>(type: "face_peca", nullable: false, defaultValue: FacePeca.Frente),
                    tipo = table.Column<TipoArea>(type: "tipo_area", nullable: false),
                    x_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    y_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    largura_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    altura_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    posicao_livre = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    cor_livre = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    quantidade_maxima = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)10),
                    limite_caracteres = table.Column<short>(type: "smallint", nullable: true),
                    tamanho_min_mm = table.Column<decimal>(type: "numeric(5,2)", nullable: true),
                    tamanho_max_mm = table.Column<decimal>(type: "numeric(5,2)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_area_personalizavel", x => x.id);
                    table.CheckConstraint("ck_area_personalizavel_altura_mm", "altura_mm > 0");
                    table.CheckConstraint("ck_area_personalizavel_largura_mm", "largura_mm > 0");
                    table.CheckConstraint("ck_area_personalizavel_limite_caracteres", "limite_caracteres > 0");
                    table.CheckConstraint("ck_area_personalizavel_quantidade_maxima", "quantidade_maxima > 0");
                    table.CheckConstraint("ck_area_personalizavel_tamanho", "tamanho_max_mm >= tamanho_min_mm");
                    table.ForeignKey(
                        name: "FK_area_personalizavel_parte_parte_id",
                        column: x => x.parte_id,
                        principalTable: "parte",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "opcao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    parte_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    valor = table.Column<string>(type: "jsonb", nullable: false),
                    acrescimo = table.Column<decimal>(type: "numeric(12,2)", nullable: false, defaultValue: 0m),
                    padrao = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    ordem = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_opcao", x => x.id);
                    table.ForeignKey(
                        name: "FK_opcao_parte_parte_id",
                        column: x => x.parte_id,
                        principalTable: "parte",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "area_fonte",
                columns: table => new
                {
                    area_id = table.Column<Guid>(type: "uuid", nullable: false),
                    fonte_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_area_fonte", x => new { x.area_id, x.fonte_id });
                    table.ForeignKey(
                        name: "FK_area_fonte_area_personalizavel_area_id",
                        column: x => x.area_id,
                        principalTable: "area_personalizavel",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_area_fonte_fonte_fonte_id",
                        column: x => x.fonte_id,
                        principalTable: "fonte",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "dependencia",
                columns: table => new
                {
                    opcao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requer_opcao_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dependencia", x => new { x.opcao_id, x.requer_opcao_id });
                    table.CheckConstraint("ck_dependencia_propria", "opcao_id <> requer_opcao_id");
                    table.ForeignKey(
                        name: "FK_dependencia_opcao_opcao_id",
                        column: x => x.opcao_id,
                        principalTable: "opcao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_dependencia_opcao_requer_opcao_id",
                        column: x => x.requer_opcao_id,
                        principalTable: "opcao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ficha_tecnica_item",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ficha_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insumo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origem = table.Column<OrigemConsumo>(type: "origem_consumo", nullable: false),
                    opcao_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tipo_consumo = table.Column<TipoConsumo>(type: "tipo_consumo", nullable: false),
                    quantidade = table.Column<decimal>(type: "numeric(12,3)", nullable: true),
                    formula = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ficha_tecnica_item", x => x.id);
                    table.CheckConstraint("ck_ficha_tecnica_item_consumo", "(tipo_consumo = 'fixo' AND quantidade IS NOT NULL AND formula IS NULL) OR (tipo_consumo = 'formula' AND formula IS NOT NULL AND quantidade IS NULL)");
                    table.CheckConstraint("ck_ficha_tecnica_item_formula", "formula ~ '^[a-z][a-z0-9_]*$'");
                    table.CheckConstraint("ck_ficha_tecnica_item_origem", "(origem = 'base' AND opcao_id IS NULL) OR (origem = 'opcao' AND opcao_id IS NOT NULL)");
                    table.CheckConstraint("ck_ficha_tecnica_item_quantidade", "quantidade > 0");
                    table.ForeignKey(
                        name: "FK_ficha_tecnica_item_ficha_tecnica_ficha_id",
                        column: x => x.ficha_id,
                        principalTable: "ficha_tecnica",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ficha_tecnica_item_insumo_insumo_id",
                        column: x => x.insumo_id,
                        principalTable: "insumo",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_ficha_tecnica_item_opcao_opcao_id",
                        column: x => x.opcao_id,
                        principalTable: "opcao",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "incompatibilidade",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    opcao_a_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opcao_b_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mensagem = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_incompatibilidade", x => x.id);
                    table.CheckConstraint("ck_incompatibilidade_ordem", "opcao_a_id < opcao_b_id");
                    table.ForeignKey(
                        name: "FK_incompatibilidade_opcao_opcao_a_id",
                        column: x => x.opcao_a_id,
                        principalTable: "opcao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_incompatibilidade_opcao_opcao_b_id",
                        column: x => x.opcao_b_id,
                        principalTable: "opcao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_area_fonte_fonte_id",
                table: "area_fonte",
                column: "fonte_id");

            migrationBuilder.CreateIndex(
                name: "IX_area_personalizavel_parte_id",
                table: "area_personalizavel",
                column: "parte_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dependencia_requer_opcao_id",
                table: "dependencia",
                column: "requer_opcao_id");

            migrationBuilder.CreateIndex(
                name: "IX_ficha_tecnica_atualizado_por",
                table: "ficha_tecnica",
                column: "atualizado_por");

            migrationBuilder.CreateIndex(
                name: "IX_ficha_tecnica_criado_por",
                table: "ficha_tecnica",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_ficha_tecnica_modelo_id_numero",
                table: "ficha_tecnica",
                columns: new[] { "modelo_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ficha_item_ficha",
                table: "ficha_tecnica_item",
                column: "ficha_id");

            migrationBuilder.CreateIndex(
                name: "IX_ficha_tecnica_item_insumo_id",
                table: "ficha_tecnica_item",
                column: "insumo_id");

            migrationBuilder.CreateIndex(
                name: "IX_ficha_tecnica_item_opcao_id",
                table: "ficha_tecnica_item",
                column: "opcao_id");

            migrationBuilder.CreateIndex(
                name: "IX_fonte_nome",
                table: "fonte",
                column: "nome",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_incompatibilidade_opcao_a_id_opcao_b_id",
                table: "incompatibilidade",
                columns: new[] { "opcao_a_id", "opcao_b_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_incompatibilidade_opcao_b_id",
                table: "incompatibilidade",
                column: "opcao_b_id");

            migrationBuilder.CreateIndex(
                name: "IX_modelo_atualizado_por",
                table: "modelo",
                column: "atualizado_por");

            migrationBuilder.CreateIndex(
                name: "IX_modelo_criado_por",
                table: "modelo",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_modelo_papel_id",
                table: "modelo",
                column: "papel_id");

            migrationBuilder.CreateIndex(
                name: "opcao_parte",
                table: "opcao",
                column: "parte_id");

            migrationBuilder.CreateIndex(
                name: "IX_papel_nome",
                table: "papel",
                column: "nome",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_parte_modelo_id_codigo",
                table: "parte",
                columns: new[] { "modelo_id", "codigo" },
                unique: true);

            // O EF não modela índice parcial: uma opção padrão por parte e uma ficha vigente por modelo.
            migrationBuilder.Sql("CREATE UNIQUE INDEX opcao_padrao_unica ON opcao (parte_id) WHERE padrao;");
            migrationBuilder.Sql("CREATE UNIQUE INDEX ficha_vigente_unica ON ficha_tecnica (modelo_id) WHERE vigente;");
            // Textos obrigatórios não podem ser só espaços; texto opcional vazio é guardado como nulo (regra do P1).
            migrationBuilder.Sql("ALTER TABLE papel ADD CONSTRAINT ck_papel_nome CHECK (trim(nome) <> '');");
            migrationBuilder.Sql("ALTER TABLE modelo ADD CONSTRAINT ck_modelo_nome CHECK (trim(nome) <> ''), ADD CONSTRAINT ck_modelo_descricao CHECK (trim(descricao) <> ''), ADD CONSTRAINT ck_modelo_tipo_peca CHECK (trim(tipo_peca) <> ''), ADD CONSTRAINT ck_modelo_encadernacao CHECK (trim(encadernacao) <> '');");
            migrationBuilder.Sql("ALTER TABLE parte ADD CONSTRAINT ck_parte_codigo CHECK (trim(codigo) <> ''), ADD CONSTRAINT ck_parte_nome CHECK (trim(nome) <> '');");
            migrationBuilder.Sql("ALTER TABLE opcao ADD CONSTRAINT ck_opcao_nome CHECK (trim(nome) <> '');");
            migrationBuilder.Sql("ALTER TABLE incompatibilidade ADD CONSTRAINT ck_incompatibilidade_mensagem CHECK (trim(mensagem) <> '');");
            migrationBuilder.Sql("ALTER TABLE fonte ADD CONSTRAINT ck_fonte_nome CHECK (trim(nome) <> ''), ADD CONSTRAINT ck_fonte_arquivo CHECK (trim(arquivo) <> ''), ADD CONSTRAINT ck_fonte_licenca CHECK (trim(licenca) <> '');");
            migrationBuilder.Sql("ALTER TABLE ficha_tecnica ADD CONSTRAINT ck_ficha_tecnica_observacao CHECK (trim(observacao) <> '');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "area_fonte");

            migrationBuilder.DropTable(
                name: "dependencia");

            migrationBuilder.DropTable(
                name: "ficha_tecnica_item");

            migrationBuilder.DropTable(
                name: "incompatibilidade");

            migrationBuilder.DropTable(
                name: "area_personalizavel");

            migrationBuilder.DropTable(
                name: "fonte");

            migrationBuilder.DropTable(
                name: "ficha_tecnica");

            migrationBuilder.DropTable(
                name: "opcao");

            migrationBuilder.DropTable(
                name: "parte");

            migrationBuilder.DropTable(
                name: "modelo");

            migrationBuilder.DropTable(
                name: "papel");

            migrationBuilder.Sql("DROP TYPE tipo_consumo;");
            migrationBuilder.Sql("DROP TYPE origem_consumo;");
            migrationBuilder.Sql("DROP TYPE tipo_area;");
            migrationBuilder.Sql("DROP TYPE face_peca;");
            migrationBuilder.Sql("DROP TYPE permissao_parte;");
        }
    }
}
