using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <inheritdoc />
    public partial class EnvioEAceite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // A papelaria passa a usar o xmin como versão: a coluna já existe no PostgreSQL.
            // A linha única nasce com valores neutros; a própria papelaria preenche os dela (RN47).
            migrationBuilder.Sql("""
                INSERT INTO papelaria (id, nome, texto_confirmacao)
                VALUES (1, 'Minha papelaria', 'Conferi nomes, datas, cores e fotos, e confirmo o pedido.')
                ON CONFLICT (id) DO NOTHING;
                """);

            // RN07: depois do aceite do papeleiro, a versão, os itens, as escolhas e o consumo não mudam.
            migrationBuilder.Sql("""
                CREATE FUNCTION versao_aceita_nao_muda() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    IF OLD.aceito_papeleiro_em IS NOT NULL THEN
                        RAISE EXCEPTION 'A versão aceita do pedido não muda.';
                    END IF;
                    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                    RETURN NEW;
                END $$;
                """);
            migrationBuilder.Sql("CREATE TRIGGER versao_imutavel BEFORE UPDATE OR DELETE ON pedido_versao FOR EACH ROW EXECUTE FUNCTION versao_aceita_nao_muda();");
            migrationBuilder.Sql("""
                CREATE FUNCTION item_de_versao_aceita_nao_muda() RETURNS trigger LANGUAGE plpgsql AS $$
                DECLARE
                    linhas jsonb[] := '{}';
                    linha jsonb;
                BEGIN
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
                """);
            foreach (var tabela in new[] { "item_versao", "item_opcao", "item_consumo" })
                migrationBuilder.Sql($"CREATE TRIGGER {tabela}_imutavel BEFORE INSERT OR UPDATE OR DELETE ON {tabela} FOR EACH ROW EXECUTE FUNCTION item_de_versao_aceita_nao_muda();");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var tabela in new[] { "item_versao", "item_opcao", "item_consumo" })
                migrationBuilder.Sql($"DROP TRIGGER {tabela}_imutavel ON {tabela};");
            migrationBuilder.Sql("DROP TRIGGER versao_imutavel ON pedido_versao;");
            migrationBuilder.Sql("DROP FUNCTION item_de_versao_aceita_nao_muda();");
            migrationBuilder.Sql("DROP FUNCTION versao_aceita_nao_muda();");
        }
    }
}
