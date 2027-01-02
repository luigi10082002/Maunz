using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <summary>
    /// A limpeza dos textos protegidos só pela função do banco, nunca por uma variável que qualquer código liga (BUG04).
    /// Escrita à mão, sem arquivo Designer.
    /// </summary>
    [DbContext(typeof(MaunzDbContext))]
    [Migration("20270102180000_FuncaoDaAnonimizacao")]
    public partial class FuncaoDaAnonimizacao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // O papel vale para o servidor inteiro: outro banco pode tê-lo criado, ou estar criando agora.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'maunz_anonimizacao') THEN
                        CREATE ROLE maunz_anonimizacao NOLOGIN;
                    END IF;
                EXCEPTION WHEN duplicate_object OR unique_violation THEN NULL;
                END $$;
                GRANT USAGE ON SCHEMA public TO maunz_anonimizacao;
                GRANT SELECT, UPDATE ON item_versao, historico_status, recebimento, devolucao TO maunz_anonimizacao;
                GRANT SELECT ON pedido, pedido_versao, conta_receber, cliente TO maunz_anonimizacao;
                """);
            migrationBuilder.Sql("""
                CREATE FUNCTION anonimizar_textos_protegidos(p_cliente uuid) RETURNS void
                LANGUAGE plpgsql SECURITY DEFINER SET search_path = public, pg_temp AS $$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM cliente WHERE id = p_cliente AND anonimizado_em IS NOT NULL) THEN
                        RAISE EXCEPTION 'Só se limpam os textos de um cliente anonimizado.';
                    END IF;
                    UPDATE item_versao SET personalizacao = jsonb_strip_nulls(jsonb_build_object('versao_formato', personalizacao->'versao_formato'))
                    WHERE versao_id IN (SELECT v.id FROM pedido_versao v JOIN pedido p ON p.id = v.pedido_id WHERE p.cliente_id = p_cliente);
                    UPDATE historico_status SET observacao = NULL
                    WHERE observacao IS NOT NULL AND pedido_id IN (SELECT id FROM pedido WHERE cliente_id = p_cliente);
                    UPDATE recebimento SET motivo_estorno = 'Removido.'
                    WHERE motivo_estorno IS NOT NULL
                        AND conta_id IN (SELECT c.id FROM conta_receber c JOIN pedido p ON p.id = c.pedido_id WHERE p.cliente_id = p_cliente);
                    UPDATE devolucao SET motivo = 'Removido.' WHERE pedido_id IN (SELECT id FROM pedido WHERE cliente_id = p_cliente);
                END $$;
                ALTER FUNCTION anonimizar_textos_protegidos(uuid) OWNER TO maunz_anonimizacao;
                REVOKE EXECUTE ON FUNCTION anonimizar_textos_protegidos(uuid) FROM PUBLIC;
                GRANT EXECUTE ON FUNCTION anonimizar_textos_protegidos(uuid) TO CURRENT_USER;
                """);
            Gatilhos(migrationBuilder, "current_user = 'maunz_anonimizacao'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            Gatilhos(migrationBuilder, "current_setting('maunz.anonimizacao', true) = 'on'");
            migrationBuilder.Sql("DROP FUNCTION anonimizar_textos_protegidos(uuid);");
            // Só as permissões neste banco: o papel fica, porque outros bancos do servidor podem usá-lo.
            migrationBuilder.Sql("DROP OWNED BY maunz_anonimizacao;");
        }

        private static void Gatilhos(MigrationBuilder migrationBuilder, string naAnonimizacao)
        {
            migrationBuilder.Sql(Anonimizacao.ItemDeVersaoAceita($"""
                IF TG_OP = 'UPDATE' AND TG_TABLE_NAME = 'item_versao' AND {naAnonimizacao} THEN
                    IF to_jsonb(NEW) - 'personalizacao' = to_jsonb(OLD) - 'personalizacao' THEN RETURN NEW; END IF;
                END IF;
                """));
            migrationBuilder.Sql(Anonimizacao.Historico($"""
                IF TG_OP = 'UPDATE' AND {naAnonimizacao} THEN
                    IF NEW.observacao IS NULL AND to_jsonb(NEW) - 'observacao' = to_jsonb(OLD) - 'observacao' THEN RETURN NEW; END IF;
                END IF;
                """));
            migrationBuilder.Sql(Anonimizacao.Recebimento($"""
                IF TG_OP = 'UPDATE' AND {naAnonimizacao} THEN
                    IF NEW.motivo_estorno = 'Removido.' AND OLD.motivo_estorno IS NOT NULL
                        AND to_jsonb(NEW) - 'motivo_estorno' = to_jsonb(OLD) - 'motivo_estorno' THEN RETURN NEW; END IF;
                END IF;
                """));
            migrationBuilder.Sql($"""
                CREATE OR REPLACE FUNCTION devolucao_somente_insercao() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF TG_OP = 'UPDATE' AND {naAnonimizacao} THEN
                        IF NEW.motivo = 'Removido.' AND to_jsonb(NEW) - 'motivo' = to_jsonb(OLD) - 'motivo' THEN RETURN NEW; END IF;
                    END IF;
                    RAISE EXCEPTION 'A tabela % só aceita inclusão.', TG_TABLE_NAME;
                END $$;
                """);
        }
    }
}
