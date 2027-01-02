using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class Anonimizacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_cliente_contato",
                table: "cliente");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "anonimizado_em",
                table: "cliente",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_cliente_contato",
                table: "cliente",
                sql: "anonimizado_em IS NOT NULL OR email IS NOT NULL OR telefone IS NOT NULL");

            // RN74: os gatilhos de imutabilidade aceitam só a limpeza dos textos livres, e só na transação que liga
            // maunz.anonimizacao (SET LOCAL). Nenhum valor, data ou ligação muda por aqui.
            migrationBuilder.Sql(ItemDeVersaoAceita("""
                IF TG_OP = 'UPDATE' AND TG_TABLE_NAME = 'item_versao' AND current_setting('maunz.anonimizacao', true) = 'on' THEN
                    IF to_jsonb(NEW) - 'personalizacao' = to_jsonb(OLD) - 'personalizacao' THEN RETURN NEW; END IF;
                END IF;
                """));
            migrationBuilder.Sql(Historico("""
                IF TG_OP = 'UPDATE' AND current_setting('maunz.anonimizacao', true) = 'on' THEN
                    IF NEW.observacao IS NULL AND to_jsonb(NEW) - 'observacao' = to_jsonb(OLD) - 'observacao' THEN RETURN NEW; END IF;
                END IF;
                """));
            migrationBuilder.Sql(Recebimento("""
                IF TG_OP = 'UPDATE' AND current_setting('maunz.anonimizacao', true) = 'on' THEN
                    IF NEW.motivo_estorno = 'Removido.' AND OLD.motivo_estorno IS NOT NULL
                        AND to_jsonb(NEW) - 'motivo_estorno' = to_jsonb(OLD) - 'motivo_estorno' THEN RETURN NEW; END IF;
                END IF;
                """));
            migrationBuilder.Sql("""
                CREATE FUNCTION devolucao_somente_insercao() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'UPDATE' AND current_setting('maunz.anonimizacao', true) = 'on' THEN
                        IF NEW.motivo = 'Removido.' AND to_jsonb(NEW) - 'motivo' = to_jsonb(OLD) - 'motivo' THEN RETURN NEW; END IF;
                    END IF;
                    RAISE EXCEPTION 'A tabela % só aceita inclusão.', TG_TABLE_NAME;
                END $$;
                """);
            migrationBuilder.Sql("DROP TRIGGER devolucao_imutavel ON devolucao;");
            migrationBuilder.Sql("CREATE TRIGGER devolucao_imutavel BEFORE UPDATE OR DELETE ON devolucao FOR EACH ROW EXECUTE FUNCTION devolucao_somente_insercao();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(ItemDeVersaoAceita(""));
            migrationBuilder.Sql(Historico(""));
            migrationBuilder.Sql(Recebimento(""));
            migrationBuilder.Sql("DROP TRIGGER devolucao_imutavel ON devolucao;");
            migrationBuilder.Sql("CREATE TRIGGER devolucao_imutavel BEFORE UPDATE OR DELETE ON devolucao FOR EACH ROW EXECUTE FUNCTION somente_insercao();");
            migrationBuilder.Sql("DROP FUNCTION devolucao_somente_insercao();");

            migrationBuilder.DropCheckConstraint(
                name: "ck_cliente_contato",
                table: "cliente");

            migrationBuilder.DropColumn(
                name: "anonimizado_em",
                table: "cliente");

            // NOT VALID: cliente já anonimizado não tem e-mail nem telefone, e os dados não voltam. A regra vale só para o que for gravado depois.
            migrationBuilder.Sql("ALTER TABLE cliente ADD CONSTRAINT ck_cliente_contato CHECK (email IS NOT NULL OR telefone IS NOT NULL) NOT VALID;");
        }

        internal static string ItemDeVersaoAceita(string excecao) => $$"""
            CREATE OR REPLACE FUNCTION item_de_versao_aceita_nao_muda() RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE
                linhas jsonb[] := '{}';
                linha jsonb;
            BEGIN
                {{excecao}}
                IF TG_OP <> 'INSERT' THEN linhas := linhas || to_jsonb(OLD); END IF;
                IF TG_OP <> 'DELETE' THEN linhas := linhas || to_jsonb(NEW); END IF;
                FOREACH linha IN ARRAY linhas LOOP
                    IF EXISTS (SELECT 1 FROM pedido_versao v
                               WHERE v.aceito_papeleiro_em IS NOT NULL
                                 AND v.id = COALESCE((linha->>'versao_id')::uuid,
                                                     (SELECT i.versao_id FROM item_versao i WHERE i.id = (linha->>'item_id')::uuid))) THEN
                        RAISE EXCEPTION 'A versão aceita do pedido não muda.';
                    END IF;
                END LOOP;
                IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                RETURN NEW;
            END $$;
            """;

        internal static string Historico(string excecao) => $$"""
            CREATE OR REPLACE FUNCTION historico_somente_insercao() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                {{excecao}}
                IF TG_OP = 'DELETE' THEN
                    IF OLD.de IS NULL AND OLD.para = 'rascunho' AND NOT EXISTS (SELECT 1 FROM pedido WHERE id = OLD.pedido_id) THEN
                        RETURN OLD;
                    END IF;
                END IF;
                RAISE EXCEPTION 'A tabela % só aceita inclusão.', TG_TABLE_NAME;
            END $$;
            """;

        internal static string Recebimento(string excecao) => $$"""
            CREATE OR REPLACE FUNCTION recebimento_so_estorno() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                {{excecao}}
                IF TG_OP = 'UPDATE' THEN
                    IF OLD.estornado_em IS NULL AND NEW.estornado_em IS NOT NULL
                        AND to_jsonb(NEW) - '{estornado_em,estornado_por,motivo_estorno}'::text[]
                          = to_jsonb(OLD) - '{estornado_em,estornado_por,motivo_estorno}'::text[] THEN
                        RETURN NEW;
                    END IF;
                END IF;
                RAISE EXCEPTION 'O recebimento não muda nem se apaga: só se estorna, uma vez.';
            END $$;
            """;
    }
}
