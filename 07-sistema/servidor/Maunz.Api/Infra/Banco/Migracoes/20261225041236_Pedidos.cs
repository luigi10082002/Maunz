using System;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Receber.Dominio;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Pedidos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Os tipos enum são criados à mão: a ordem dos rótulos importa e o gerador do EF os ordena por nome.
            migrationBuilder.Sql("CREATE TYPE status_pedido AS ENUM ('rascunho', 'enviado', 'aguardando_sinal', 'sinal_pago', 'em_producao', 'pronto', 'entregue', 'cancelado');");
            migrationBuilder.Sql("CREATE TYPE canal_pedido AS ENUM ('site', 'balcao', 'whatsapp');");
            migrationBuilder.Sql("CREATE TYPE tipo_solicitacao AS ENUM ('alteracao', 'cancelamento');");
            migrationBuilder.Sql("CREATE TYPE status_solicitacao AS ENUM ('pendente', 'aguardando_cliente', 'aceita', 'negada', 'recusada_cliente', 'retirada');");
            migrationBuilder.Sql("CREATE TYPE tipo_cobranca AS ENUM ('sinal', 'saldo');");

            migrationBuilder.CreateTable(
                name: "pedido",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    numero = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    canal = table.Column<CanalPedido>(type: "canal_pedido", nullable: false, defaultValue: CanalPedido.Site),
                    versao_vigente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<StatusPedido>(type: "status_pedido", nullable: false, defaultValue: StatusPedido.Rascunho),
                    entrega_prevista = table.Column<DateOnly>(type: "date", nullable: true),
                    fechado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    entregue_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    termos_aceitos_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    termos_versao = table.Column<short>(type: "smallint", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pedido", x => x.id);
                    table.CheckConstraint("ck_pedido_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_pedido_cliente_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "cliente",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_pedido_usuario_atualizado_por",
                        column: x => x.atualizado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_pedido_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "comentario",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    texto = table.Column<string>(type: "text", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_comentario", x => x.id);
                    table.CheckConstraint("ck_comentario_texto", "trim(texto) <> ''");
                    table.ForeignKey(
                        name: "FK_comentario_pedido_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_comentario_usuario_autor_id",
                        column: x => x.autor_id,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "conta_receber",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<TipoCobranca>(type: "tipo_cobranca", nullable: false),
                    valor = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    vencimento = table.Column<DateOnly>(type: "date", nullable: true),
                    cancelada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    atualizado_por = table.Column<Guid>(type: "uuid", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_conta_receber", x => x.id);
                    table.CheckConstraint("ck_conta_receber_valor", "valor > 0");
                    table.CheckConstraint("ck_conta_receber_vencimento", "tipo = 'sinal' OR vencimento IS NOT NULL");
                    table.CheckConstraint("ck_conta_receber_versao", "versao > 0");
                    table.ForeignKey(
                        name: "FK_conta_receber_pedido_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_conta_receber_usuario_atualizado_por",
                        column: x => x.atualizado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_conta_receber_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "historico_status",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    de = table.Column<StatusPedido>(type: "status_pedido", nullable: true),
                    para = table.Column<StatusPedido>(type: "status_pedido", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    observacao = table.Column<string>(type: "text", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_historico_status", x => x.id);
                    table.CheckConstraint("ck_historico_status_observacao", "trim(observacao) <> ''");
                    table.ForeignKey(
                        name: "FK_historico_status_pedido_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_historico_status_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "notificacao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    tentativas = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)0),
                    ultimo_erro = table.Column<string>(type: "text", nullable: true),
                    proxima_tentativa_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    enviado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notificacao", x => x.id);
                    table.CheckConstraint("ck_notificacao_tentativas", "tentativas >= 0");
                    table.CheckConstraint("ck_notificacao_tipo", "trim(tipo) <> ''");
                    table.ForeignKey(
                        name: "FK_notificacao_pedido_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_notificacao_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "pedido_versao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<short>(type: "smallint", nullable: false),
                    criado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    ajuste = table.Column<decimal>(type: "numeric(12,2)", nullable: false, defaultValue: 0m),
                    total = table.Column<decimal>(type: "numeric(12,2)", nullable: false),
                    aceito_cliente_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    aceito_papeleiro_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pedido_versao", x => x.id);
                    table.UniqueConstraint("AK_pedido_versao_id_pedido_id", x => new { x.id, x.pedido_id });
                    table.CheckConstraint("ck_pedido_versao_numero", "numero > 0");
                    table.CheckConstraint("ck_pedido_versao_total", "total >= 0");
                    table.ForeignKey(
                        name: "FK_pedido_versao_pedido_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_pedido_versao_usuario_criado_por",
                        column: x => x.criado_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "item_versao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    versao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    modelo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequencia = table.Column<short>(type: "smallint", nullable: false),
                    quantidade = table.Column<short>(type: "smallint", nullable: false, defaultValue: (short)1),
                    modelo_copia = table.Column<string>(type: "jsonb", nullable: false),
                    personalizacao = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                    grossura_mm = table.Column<decimal>(type: "numeric(6,2)", nullable: false),
                    corte_elastico_mm = table.Column<decimal>(type: "numeric(6,1)", nullable: true),
                    preco_unitario = table.Column<decimal>(type: "numeric(12,2)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_item_versao", x => x.id);
                    table.CheckConstraint("ck_item_versao_corte_elastico_mm", "corte_elastico_mm > 0");
                    table.CheckConstraint("ck_item_versao_grossura_mm", "grossura_mm > 0");
                    table.CheckConstraint("ck_item_versao_preco_unitario", "preco_unitario >= 0");
                    table.CheckConstraint("ck_item_versao_quantidade", "quantidade > 0");
                    table.ForeignKey(
                        name: "FK_item_versao_modelo_modelo_id",
                        column: x => x.modelo_id,
                        principalTable: "modelo",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_item_versao_pedido_versao_versao_id",
                        column: x => x.versao_id,
                        principalTable: "pedido_versao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "solicitacao",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    versao_base_id = table.Column<Guid>(type: "uuid", nullable: false),
                    versao_proposta_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tipo = table.Column<TipoSolicitacao>(type: "tipo_solicitacao", nullable: false),
                    status = table.Column<StatusSolicitacao>(type: "status_solicitacao", nullable: false, defaultValue: StatusSolicitacao.Pendente),
                    descricao = table.Column<string>(type: "text", nullable: true),
                    nova_entrega = table.Column<DateOnly>(type: "date", nullable: true),
                    resposta = table.Column<string>(type: "text", nullable: true),
                    respondido_por = table.Column<Guid>(type: "uuid", nullable: true),
                    respondido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solicitacao", x => x.id);
                    table.CheckConstraint("ck_solicitacao_descricao", "trim(descricao) <> ''");
                    table.CheckConstraint("ck_solicitacao_negada_resposta", "status <> 'negada' OR resposta IS NOT NULL");
                    table.CheckConstraint("ck_solicitacao_resposta", "trim(resposta) <> ''");
                    table.ForeignKey(
                        name: "FK_solicitacao_pedido_pedido_id",
                        column: x => x.pedido_id,
                        principalTable: "pedido",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_solicitacao_pedido_versao_versao_base_id",
                        column: x => x.versao_base_id,
                        principalTable: "pedido_versao",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_solicitacao_pedido_versao_versao_proposta_id",
                        column: x => x.versao_proposta_id,
                        principalTable: "pedido_versao",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_solicitacao_usuario_respondido_por",
                        column: x => x.respondido_por,
                        principalTable: "usuario",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "item_consumo",
                columns: table => new
                {
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    insumo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantidade = table.Column<decimal>(type: "numeric(12,3)", nullable: false),
                    custo_unitario = table.Column<decimal>(type: "numeric(12,4)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_item_consumo", x => new { x.item_id, x.insumo_id });
                    table.CheckConstraint("ck_item_consumo_custo_unitario", "custo_unitario >= 0");
                    table.CheckConstraint("ck_item_consumo_quantidade", "quantidade > 0");
                    table.ForeignKey(
                        name: "FK_item_consumo_insumo_insumo_id",
                        column: x => x.insumo_id,
                        principalTable: "insumo",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_item_consumo_item_versao_item_id",
                        column: x => x.item_id,
                        principalTable: "item_versao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "item_opcao",
                columns: table => new
                {
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parte_codigo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    opcao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome_opcao = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    acrescimo = table.Column<decimal>(type: "numeric(12,2)", nullable: false, defaultValue: 0m)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_item_opcao", x => new { x.item_id, x.parte_codigo });
                    table.CheckConstraint("ck_item_opcao_nome_opcao", "trim(nome_opcao) <> ''");
                    table.CheckConstraint("ck_item_opcao_parte_codigo", "trim(parte_codigo) <> ''");
                    table.ForeignKey(
                        name: "FK_item_opcao_item_versao_item_id",
                        column: x => x.item_id,
                        principalTable: "item_versao",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_item_opcao_opcao_opcao_id",
                        column: x => x.opcao_id,
                        principalTable: "opcao",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "comentario_pedido",
                table: "comentario",
                columns: new[] { "pedido_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "IX_comentario_autor_id",
                table: "comentario",
                column: "autor_id");

            migrationBuilder.CreateIndex(
                name: "conta_receber_tipo_unica",
                table: "conta_receber",
                columns: new[] { "pedido_id", "tipo" },
                unique: true,
                filter: "cancelada_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "conta_receber_vencimento",
                table: "conta_receber",
                column: "vencimento",
                filter: "cancelada_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_conta_receber_atualizado_por",
                table: "conta_receber",
                column: "atualizado_por");

            migrationBuilder.CreateIndex(
                name: "IX_conta_receber_criado_por",
                table: "conta_receber",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "historico_pedido",
                table: "historico_status",
                columns: new[] { "pedido_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "IX_historico_status_usuario_id",
                table: "historico_status",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "IX_item_consumo_insumo_id",
                table: "item_consumo",
                column: "insumo_id");

            migrationBuilder.CreateIndex(
                name: "IX_item_opcao_opcao_id",
                table: "item_opcao",
                column: "opcao_id");

            migrationBuilder.CreateIndex(
                name: "IX_item_versao_modelo_id",
                table: "item_versao",
                column: "modelo_id");

            migrationBuilder.CreateIndex(
                name: "IX_item_versao_versao_id_sequencia",
                table: "item_versao",
                columns: new[] { "versao_id", "sequencia" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_notificacao_pedido_id",
                table: "notificacao",
                column: "pedido_id");

            migrationBuilder.CreateIndex(
                name: "IX_notificacao_usuario_id",
                table: "notificacao",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "notificacao_fila",
                table: "notificacao",
                column: "proxima_tentativa_em",
                filter: "enviado_em IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_pedido_atualizado_por",
                table: "pedido",
                column: "atualizado_por");

            migrationBuilder.CreateIndex(
                name: "IX_pedido_criado_por",
                table: "pedido",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_pedido_numero",
                table: "pedido",
                column: "numero",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "pedido_cliente",
                table: "pedido",
                columns: new[] { "cliente_id", "criado_em" },
                descending: new[] { false, true });

            migrationBuilder.CreateIndex(
                name: "pedido_status",
                table: "pedido",
                columns: new[] { "status", "atualizado_em" });

            migrationBuilder.CreateIndex(
                name: "IX_pedido_versao_criado_por",
                table: "pedido_versao",
                column: "criado_por");

            migrationBuilder.CreateIndex(
                name: "IX_pedido_versao_pedido_id_numero",
                table: "pedido_versao",
                columns: new[] { "pedido_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_solicitacao_pedido_id",
                table: "solicitacao",
                column: "pedido_id");

            migrationBuilder.CreateIndex(
                name: "IX_solicitacao_respondido_por",
                table: "solicitacao",
                column: "respondido_por");

            migrationBuilder.CreateIndex(
                name: "IX_solicitacao_versao_base_id",
                table: "solicitacao",
                column: "versao_base_id");

            migrationBuilder.CreateIndex(
                name: "IX_solicitacao_versao_proposta_id",
                table: "solicitacao",
                column: "versao_proposta_id");

            // Garante que a versão vigente pertence ao próprio pedido (o EF não modela o ciclo entre as duas tabelas).
            migrationBuilder.Sql("ALTER TABLE pedido ADD CONSTRAINT pedido_versao_vigente_fk FOREIGN KEY (versao_vigente_id, id) REFERENCES pedido_versao (id, pedido_id);");
            migrationBuilder.Sql("CREATE UNIQUE INDEX solicitacao_aberta_unica ON solicitacao (pedido_id) WHERE status IN ('pendente', 'aguardando_cliente');");

            // Histórico só aceita inclusão. A exceção é a linha da criação, que sai junto quando um rascunho nunca enviado é apagado:
            // um pedido já enviado tem outras linhas, e a recusa delas desfaz o apagamento inteiro.
            migrationBuilder.Sql("""
                CREATE FUNCTION historico_somente_insercao() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'DELETE' THEN
                        IF OLD.de IS NULL AND OLD.para = 'rascunho' AND NOT EXISTS (SELECT 1 FROM pedido WHERE id = OLD.pedido_id) THEN
                            RETURN OLD;
                        END IF;
                    END IF;
                    RAISE EXCEPTION 'A tabela % só aceita inclusão.', TG_TABLE_NAME;
                END $$;
                """);
            migrationBuilder.Sql("CREATE TRIGGER historico_imutavel BEFORE UPDATE OR DELETE ON historico_status FOR EACH ROW EXECUTE FUNCTION historico_somente_insercao();");
            migrationBuilder.Sql("CREATE TRIGGER historico_sem_truncate BEFORE TRUNCATE ON historico_status FOR EACH STATEMENT EXECUTE FUNCTION somente_insercao();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("ALTER TABLE pedido DROP CONSTRAINT pedido_versao_vigente_fk;");

            migrationBuilder.DropTable(
                name: "comentario");

            migrationBuilder.DropTable(
                name: "conta_receber");

            migrationBuilder.DropTable(
                name: "historico_status");

            migrationBuilder.DropTable(
                name: "item_consumo");

            migrationBuilder.DropTable(
                name: "item_opcao");

            migrationBuilder.DropTable(
                name: "notificacao");

            migrationBuilder.DropTable(
                name: "solicitacao");

            migrationBuilder.DropTable(
                name: "item_versao");

            migrationBuilder.DropTable(
                name: "pedido_versao");

            migrationBuilder.DropTable(
                name: "pedido");

            foreach (var tipo in new[] { "status_pedido", "canal_pedido", "tipo_solicitacao", "status_solicitacao", "tipo_cobranca" })
                migrationBuilder.Sql($"DROP TYPE {tipo};");
            migrationBuilder.Sql("DROP FUNCTION historico_somente_insercao();");
        }
    }
}
