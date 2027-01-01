#pragma warning disable EF1002 // SQL montado só com constantes do próprio teste
using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using System.Runtime.CompilerServices;

namespace Maunz.Api.Testes;

/// <summary>Restrições das tabelas do catálogo e da ficha técnica (P2), conferidas no PostgreSQL real.</summary>
[Collection(BancoColecao.Nome)]
public sealed class CatalogoBancoTestes(BancoFixture banco)
{
    private const string ViolaCheck = PostgresErrorCodes.CheckViolation;
    private const string ViolaUnico = PostgresErrorCodes.UniqueViolation;

    private static readonly (string, string)[] MedidasA5 =
    [
        ("largura_capa_mm", "145"), ("altura_capa_mm", "215"), ("largura_miolo_mm", "140"), ("altura_miolo_mm", "200"), ("folhas", "96"), ("espessura_capa_mm", "1.9"),
        ("maximo_furos", "16"), ("lado_furo_mm", "8"), ("espaco_furos_mm", "2.5"), ("margem_vertical_mm", "20"), ("margem_furo_mm", "3"), ("comprimento_wireo_mm", "190"),
    ];

    private static readonly Guid Papel = Guid.NewGuid(), Modelo = Guid.NewGuid(), Parte = Guid.NewGuid(), Insumo = Guid.NewGuid();

    /// <summary>Banco migrado com um papel, um modelo, uma parte e um insumo para as linhas de teste.</summary>
    private async Task<MaunzDbContext> ContextoAsync(bool vazio = false)
    {
        var c = new MaunzDbContext(new DbContextOptionsBuilder<MaunzDbContext>().UseNpgsql(vazio ? await banco.CriarBancoVazioAsync() : await banco.CriarBancoAsync(), MaunzDbContext.MapearEnums).Options);
        await c.MigrarAsync();
        // As medidas do modelo não têm valor padrão no esquema; aqui as do A5 poupam repeti-las em cada INSERT.
        foreach (var (coluna, valor) in MedidasA5)
            await c.Database.ExecuteSqlRawAsync($"ALTER TABLE modelo ALTER COLUMN {coluna} SET DEFAULT {valor}");
        await Sql(c, $"INSERT INTO papel (id, nome, gramatura, espessura_folha_mm) VALUES ({Papel}, 'Sulfite 90 g', 90, 0.1)");
        await Sql(c, $"INSERT INTO modelo (id, papel_id, nome, preco_base) VALUES ({Modelo}, {Papel}, 'Wire-o A5', 40)");
        await Sql(c, $"INSERT INTO parte (id, modelo_id, codigo, nome) VALUES ({Parte}, {Modelo}, 'elastico', 'Elástico')");
        await Sql(c, $"INSERT INTO insumo (id, nome, unidade) VALUES ({Insumo}, 'Elástico', 'm'::unidade_medida)");
        return c;
    }

    private static Task<int> Sql(MaunzDbContext c, FormattableString comando) => c.Database.ExecuteSqlAsync(comando);

    private static async Task Recusa(string codigo, Task tarefa)
    {
        var erro = await Assert.ThrowsAsync<PostgresException>(() => tarefa);
        Assert.Equal(codigo, erro.SqlState);
    }

    private static Task<int> NovoPapel(MaunzDbContext c, string nome = "P", int gramatura = 75, decimal espessura = 0.08m) =>
        Sql(c, $"INSERT INTO papel (nome, gramatura, espessura_folha_mm) VALUES ({nome}, {gramatura}, {espessura})");

    private static Task<int> NovoModelo(MaunzDbContext c, string nome = "M", decimal preco = 10m, int? prazo = null, string? descricao = null) =>
        Sql(c, $"INSERT INTO modelo (papel_id, nome, preco_base, prazo_dias_uteis, descricao) VALUES ({Papel}, {nome}, {preco}, {prazo}, {descricao})");

    private static async Task<Guid> NovaOpcao(MaunzDbContext c, string nome = "O", bool padrao = false, Guid? parte = null)
    {
        var id = Guid.NewGuid();
        await Sql(c, $"INSERT INTO opcao (id, parte_id, nome, valor, padrao) VALUES ({id}, {parte ?? Parte}, {nome}, '{{}}'::jsonb, {padrao})");
        return id;
    }

    [Fact]
    public async Task Papel_recusa_gramatura_espessura_zero_e_nome_repetido()
    {
        await using var c = await ContextoAsync();
        await NovoPapel(c);
        await Recusa(ViolaCheck, NovoPapel(c, "A", gramatura: 0));
        await Recusa(ViolaCheck, NovoPapel(c, "B", espessura: 0m));
        await Recusa(ViolaUnico, NovoPapel(c, "P"));
    }

    [Fact]
    public async Task Modelo_recusa_preco_negativo_e_prazo_zero_e_aceita_limites()
    {
        await using var c = await ContextoAsync();
        await NovoModelo(c, "Zero", preco: 0m, prazo: 1);
        await Recusa(ViolaCheck, NovoModelo(c, "Neg", preco: -0.01m));
        await Recusa(ViolaCheck, NovoModelo(c, "Prazo", prazo: 0));
    }

    [Theory]
    [InlineData("largura_capa_mm")]
    [InlineData("altura_capa_mm")]
    [InlineData("largura_miolo_mm")]
    [InlineData("altura_miolo_mm")]
    [InlineData("folhas")]
    [InlineData("espessura_capa_mm")]
    [InlineData("maximo_furos")]
    [InlineData("lado_furo_mm")]
    [InlineData("espaco_furos_mm")]
    [InlineData("margem_furo_mm")]
    [InlineData("comprimento_wireo_mm")]
    public async Task Modelo_recusa_medida_zero_negativa_ou_ausente_e_aceita_positiva(string coluna)
    {
        await using var c = await ContextoAsync();
        await c.Database.ExecuteSqlRawAsync($"UPDATE modelo SET {coluna} = 1");
        await Recusa(ViolaCheck, c.Database.ExecuteSqlRawAsync($"UPDATE modelo SET {coluna} = 0"));
        await Recusa(ViolaCheck, c.Database.ExecuteSqlRawAsync($"UPDATE modelo SET {coluna} = -1"));
        await Recusa(PostgresErrorCodes.NotNullViolation, c.Database.ExecuteSqlRawAsync($"UPDATE modelo SET {coluna} = NULL"));
    }

    [Fact]
    public async Task Modelo_aceita_margem_vertical_zero_e_sobra_da_dobra_zero_ou_nula_mas_nao_negativas()
    {
        await using var c = await ContextoAsync();
        await Sql(c, $"UPDATE modelo SET margem_vertical_mm = 0, sobra_dobra_mm = 0");
        await Sql(c, $"UPDATE modelo SET sobra_dobra_mm = NULL");
        await Recusa(ViolaCheck, Sql(c, $"UPDATE modelo SET margem_vertical_mm = -0.01"));
        await Recusa(ViolaCheck, Sql(c, $"UPDATE modelo SET sobra_dobra_mm = -0.01"));
        await Recusa(PostgresErrorCodes.NotNullViolation, Sql(c, $"UPDATE modelo SET margem_vertical_mm = NULL"));
    }

    [Fact]
    public async Task Modelo_tem_padroes_de_caderno_wire_o()
    {
        await using var c = await ContextoAsync();
        var m = await c.Modelos.SingleAsync();
        Assert.Equal(("caderno", "wire-o", false), (m.TipoPeca, m.Encadernacao, m.Publicado));
    }

    [Theory]
    [InlineData("INSERT INTO papel (nome, gramatura, espessura_folha_mm) VALUES (' ', 75, 0.08)")]
    [InlineData("INSERT INTO modelo (papel_id, nome, preco_base) SELECT id, '', 1 FROM papel")]
    [InlineData("INSERT INTO modelo (papel_id, nome, preco_base, descricao) SELECT id, 'X', 1, ' ' FROM papel")]
    [InlineData("INSERT INTO modelo (papel_id, nome, preco_base, tipo_peca) SELECT id, 'X', 1, '' FROM papel")]
    [InlineData("INSERT INTO modelo (papel_id, nome, preco_base, encadernacao) SELECT id, 'X', 1, ' ' FROM papel")]
    [InlineData("INSERT INTO parte (modelo_id, codigo, nome) SELECT id, ' ', 'N' FROM modelo")]
    [InlineData("INSERT INTO parte (modelo_id, codigo, nome) SELECT id, 'c', '' FROM modelo")]
    [InlineData("INSERT INTO opcao (parte_id, nome, valor) SELECT id, '  ', '1' FROM parte")]
    [InlineData("INSERT INTO fonte (nome, arquivo, licenca) VALUES ('', 'a.woff2', 'OFL')")]
    [InlineData("INSERT INTO fonte (nome, arquivo, licenca) VALUES ('F', ' ', 'OFL')")]
    [InlineData("INSERT INTO fonte (nome, arquivo, licenca) VALUES ('F', 'a.woff2', '')")]
    [InlineData("INSERT INTO ficha_tecnica (modelo_id, numero, observacao) SELECT id, 1, ' ' FROM modelo")]
    public async Task Recusa_texto_obrigatorio_vazio_e_texto_opcional_vazio(string sql)
    {
        await using var c = await ContextoAsync();
        await Recusa(ViolaCheck, c.Database.ExecuteSqlRawAsync(sql));
    }

    [Fact]
    public async Task Texto_opcional_nulo_e_aceito()
    {
        await using var c = await ContextoAsync();
        await NovoModelo(c, "Sem descrição", descricao: null);
        await Sql(c, $"INSERT INTO ficha_tecnica (modelo_id, numero) VALUES ({Modelo}, 1)");
    }

    [Fact]
    public async Task Modelo_exige_papel_existente_e_papel_em_uso_nao_e_apagado()
    {
        await using var c = await ContextoAsync();
        await Recusa(PostgresErrorCodes.ForeignKeyViolation,
            Sql(c, $"INSERT INTO modelo (papel_id, nome, preco_base) VALUES ({Guid.NewGuid()}, 'X', 1)"));
        await Recusa(PostgresErrorCodes.ForeignKeyViolation, Sql(c, $"DELETE FROM papel"));
    }

    [Fact]
    public async Task Parte_recusa_codigo_repetido_no_modelo_e_aceita_em_outro_modelo()
    {
        await using var c = await ContextoAsync();
        await Recusa(ViolaUnico, Sql(c, $"INSERT INTO parte (modelo_id, codigo, nome) VALUES ({Modelo}, 'elastico', 'Outro')"));
        await NovoModelo(c, "Outro modelo");
        await Sql(c, $"INSERT INTO parte (modelo_id, codigo, nome) SELECT id, 'elastico', 'E' FROM modelo WHERE nome = 'Outro modelo'");
    }

    [Fact]
    public async Task Parte_recusa_permissao_fora_do_enum_e_apagar_o_modelo_leva_as_partes()
    {
        await using var c = await ContextoAsync();
        await Recusa(PostgresErrorCodes.InvalidTextRepresentation,
            Sql(c, $"INSERT INTO parte (modelo_id, codigo, nome, permissao) VALUES ({Modelo}, 'x', 'X', 'total'::permissao_parte)"));
        await Sql(c, $"DELETE FROM modelo");
        Assert.Equal(0, await c.Partes.CountAsync());
    }

    [Fact]
    public async Task Opcao_permite_uma_so_padrao_por_parte_e_valor_e_json()
    {
        await using var c = await ContextoAsync();
        await NovaOpcao(c, "A", padrao: true);
        await NovaOpcao(c, "B", padrao: false);
        await NovaOpcao(c, "C", padrao: false);
        await Recusa(ViolaUnico, NovaOpcao(c, "D", padrao: true));

        await Sql(c, $"INSERT INTO parte (id, modelo_id, codigo, nome) VALUES ({Guid.NewGuid()}, {Modelo}, 'cor', 'Cor')");
        var outra = await c.Partes.Where(p => p.Codigo == "cor").Select(p => p.Id).SingleAsync();
        await NovaOpcao(c, "E", padrao: true, parte: outra);

        Assert.Equal(0m, await c.Opcoes.Where(o => o.Nome == "A").Select(o => o.Acrescimo).SingleAsync());
        Assert.Equal("{}", await c.Opcoes.Where(o => o.Nome == "A").Select(o => o.Valor).SingleAsync());
    }

    [Fact]
    public async Task Incompatibilidade_exige_a_menor_que_b_sem_repetir_o_par()
    {
        await using var c = await ContextoAsync();
        var par = new[] { await NovaOpcao(c, "A"), await NovaOpcao(c, "B") }.Order().ToArray();
        await Sql(c, $"INSERT INTO incompatibilidade (opcao_a_id, opcao_b_id, mensagem) VALUES ({par[0]}, {par[1]}, 'Não combinam')");
        await Recusa(ViolaUnico, Sql(c, $"INSERT INTO incompatibilidade (opcao_a_id, opcao_b_id, mensagem) VALUES ({par[0]}, {par[1]}, 'Repetido')"));
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO incompatibilidade (opcao_a_id, opcao_b_id, mensagem) VALUES ({par[1]}, {par[0]}, 'Invertido')"));
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO incompatibilidade (opcao_a_id, opcao_b_id, mensagem) VALUES ({par[0]}, {par[0]}, 'Igual')"));
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO incompatibilidade (opcao_a_id, opcao_b_id, mensagem) VALUES ({par[0]}, {par[1]}, ' ')"));
    }

    [Fact]
    public async Task Dependencia_recusa_opcao_que_depende_de_si_e_par_repetido()
    {
        await using var c = await ContextoAsync();
        var a = await NovaOpcao(c, "Tag");
        var b = await NovaOpcao(c, "Elástico");
        await Sql(c, $"INSERT INTO dependencia (opcao_id, requer_opcao_id) VALUES ({a}, {b})");
        await Sql(c, $"INSERT INTO dependencia (opcao_id, requer_opcao_id) VALUES ({b}, {a})");
        await Recusa(ViolaUnico, Sql(c, $"INSERT INTO dependencia (opcao_id, requer_opcao_id) VALUES ({a}, {b})"));
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO dependencia (opcao_id, requer_opcao_id) VALUES ({a}, {a})"));
    }

    private static Task<int> NovaArea(MaunzDbContext c, Guid parte, decimal largura = 50m, decimal altura = 30m, int quantidade = 10, int? limite = null, decimal? min = null, decimal? max = null) =>
        Sql(c, $"INSERT INTO area_personalizavel (parte_id, tipo, x_mm, y_mm, largura_mm, altura_mm, quantidade_maxima, limite_caracteres, tamanho_min_mm, tamanho_max_mm) VALUES ({parte}, 'texto'::tipo_area, 10, 10, {largura}, {altura}, {quantidade}, {limite}, {min}, {max})");

    [Fact]
    public async Task Area_recusa_medidas_e_limites_invalidos_e_aceita_validos()
    {
        await using var c = await ContextoAsync();
        await NovaArea(c, Parte, limite: 40, min: 3m, max: 3m);
        await Sql(c, $"DELETE FROM area_personalizavel");
        await Recusa(ViolaCheck, NovaArea(c, Parte, largura: 0m));
        await Recusa(ViolaCheck, NovaArea(c, Parte, altura: -1m));
        await Recusa(ViolaCheck, NovaArea(c, Parte, quantidade: 0));
        await Recusa(ViolaCheck, NovaArea(c, Parte, limite: 0));
        await Recusa(ViolaCheck, NovaArea(c, Parte, min: 5m, max: 4m));
    }

    [Fact]
    public async Task Area_recusa_tipo_e_face_fora_do_enum()
    {
        await using var c = await ContextoAsync();
        await Recusa(PostgresErrorCodes.InvalidTextRepresentation,
            Sql(c, $"INSERT INTO area_personalizavel (parte_id, tipo, x_mm, y_mm, largura_mm, altura_mm) VALUES ({Parte}, 'video'::tipo_area, 0, 0, 1, 1)"));
        await Recusa(PostgresErrorCodes.InvalidTextRepresentation,
            Sql(c, $"INSERT INTO area_personalizavel (parte_id, face, tipo, x_mm, y_mm, largura_mm, altura_mm) VALUES ({Parte}, 'lado'::face_peca, 'texto'::tipo_area, 0, 0, 1, 1)"));
        await Sql(c, $"INSERT INTO area_personalizavel (parte_id, face, tipo, x_mm, y_mm, largura_mm, altura_mm) VALUES ({Parte}, 'verso'::face_peca, 'imagem'::tipo_area, 0, 0, 1, 1)");
    }

    [Fact]
    public async Task Area_limite_de_caracteres_e_quantidade_maxima_aceitam_o_minimo_e_recusam_zero()
    {
        await using var c = await ContextoAsync();
        await NovaArea(c, Parte, quantidade: 1, limite: 1);
        await Sql(c, $"DELETE FROM area_personalizavel");
        await Recusa(ViolaCheck, NovaArea(c, Parte, quantidade: 0));
        await Recusa(ViolaCheck, NovaArea(c, Parte, limite: -1));
        await Recusa(ViolaCheck, NovaArea(c, Parte, limite: 0));
    }

    [Fact]
    public async Task Area_tem_padroes_e_so_uma_por_parte()
    {
        await using var c = await ContextoAsync();
        await NovaArea(c, Parte);
        await Recusa(ViolaUnico, NovaArea(c, Parte));
        var a = await c.Areas.SingleAsync();
        Assert.Equal((FacePeca.Frente, false, false, (short)10), (a.Face, a.PosicaoLivre, a.CorLivre, a.QuantidadeMaxima));
    }

    [Fact]
    public async Task Fonte_recusa_nome_repetido_e_area_fonte_recusa_par_repetido()
    {
        await using var c = await ContextoAsync();
        await Sql(c, $"INSERT INTO fonte (nome, arquivo, licenca) VALUES ('Lato', 'lato.woff2', 'OFL')");
        await Recusa(ViolaUnico, Sql(c, $"INSERT INTO fonte (nome, arquivo, licenca) VALUES ('Lato', 'outro.woff2', 'OFL')"));

        await NovaArea(c, Parte);
        var area = await c.Areas.Select(a => a.Id).SingleAsync();
        var fonte = await c.Fontes.Where(f => f.Nome == "Lato").Select(f => f.Id).SingleAsync();
        await Sql(c, $"INSERT INTO area_fonte (area_id, fonte_id) VALUES ({area}, {fonte})");
        await Recusa(ViolaUnico, Sql(c, $"INSERT INTO area_fonte (area_id, fonte_id) VALUES ({area}, {fonte})"));
    }

    private static Task<int> NovaFicha(MaunzDbContext c, int numero, bool vigente = false, Guid? modelo = null) =>
        Sql(c, $"INSERT INTO ficha_tecnica (modelo_id, numero, vigente) VALUES ({modelo ?? Modelo}, {numero}, {vigente})");

    [Fact]
    public async Task Ficha_numera_por_modelo_e_recusa_numero_repetido_ou_zero()
    {
        await using var c = await ContextoAsync();
        await NovaFicha(c, 1);
        await NovaFicha(c, 2);
        await Recusa(ViolaUnico, NovaFicha(c, 2));
        await Recusa(ViolaCheck, NovaFicha(c, 0));

        await NovoModelo(c, "Outro");
        await NovaFicha(c, 1, modelo: await c.Modelos.Where(m => m.Nome == "Outro").Select(m => m.Id).SingleAsync());
    }

    [Fact]
    public async Task Ficha_permite_uma_so_vigente_por_modelo()
    {
        await using var c = await ContextoAsync();
        await NovaFicha(c, 1, vigente: true);
        await NovaFicha(c, 2, vigente: false);
        await NovaFicha(c, 3, vigente: false);
        await Recusa(ViolaUnico, NovaFicha(c, 4, vigente: true));
        await Recusa(ViolaUnico, Sql(c, $"UPDATE ficha_tecnica SET vigente = true WHERE numero = 2"));

        // Trocar a vigente: desliga a antiga e liga a nova na mesma transação.
        await using var t = await c.Database.BeginTransactionAsync();
        await Sql(c, $"UPDATE ficha_tecnica SET vigente = false WHERE numero = 1");
        await Sql(c, $"UPDATE ficha_tecnica SET vigente = true WHERE numero = 2");
        await t.CommitAsync();

        await NovoModelo(c, "Outro");
        await NovaFicha(c, 1, vigente: true, modelo: await c.Modelos.Where(m => m.Nome == "Outro").Select(m => m.Id).SingleAsync());
    }

    private static async Task<Guid> FichaVigente(MaunzDbContext c)
    {
        await NovaFicha(c, 1, vigente: true);
        return await c.Fichas.Select(f => f.Id).SingleAsync();
    }

    private static Task<int> NovoItem(MaunzDbContext c, Guid ficha, string origem, Guid? opcao, string tipo, decimal? quantidade, string? formula) =>
        Sql(c, $"INSERT INTO ficha_tecnica_item (ficha_id, insumo_id, origem, opcao_id, tipo_consumo, quantidade, formula) VALUES ({ficha}, {Insumo}, {origem}::origem_consumo, {opcao}, {tipo}::tipo_consumo, {quantidade}, {formula})");

    [Fact]
    public async Task Item_aceita_consumo_fixo_ou_por_formula_e_recusa_os_dois_ou_nenhum()
    {
        await using var c = await ContextoAsync();
        var f = await FichaVigente(c);
        await NovoItem(c, f, "base", null, "fixo", 1.5m, null);
        await NovoItem(c, f, "base", null, "formula", null, "corte_elastico");
        await Recusa(ViolaCheck, NovoItem(c, f, "base", null, "fixo", 1m, "corte_elastico"));
        await Recusa(ViolaCheck, NovoItem(c, f, "base", null, "formula", 1m, "corte_elastico"));
        await Recusa(ViolaCheck, NovoItem(c, f, "base", null, "fixo", null, null));
        await Recusa(ViolaCheck, NovoItem(c, f, "base", null, "formula", null, null));
        await Recusa(ViolaCheck, NovoItem(c, f, "base", null, "fixo", null, "corte_elastico"));
    }

    [Theory]
    [InlineData("corte_elastico", true)]
    [InlineData("a", true)]
    [InlineData("f2_x", true)]
    [InlineData("Corte", false)]
    [InlineData("2corte", false)]
    [InlineData("_corte", false)]
    [InlineData("corte-elastico", false)]
    [InlineData("corte elastico", false)]
    [InlineData("corte();", false)]
    [InlineData("a+b", false)]
    [InlineData("", false)]
    public async Task Item_so_aceita_formula_em_minusculas_e_sublinhado(string formula, bool aceita)
    {
        await using var c = await ContextoAsync();
        var f = await FichaVigente(c);
        var grava = NovoItem(c, f, "base", null, "formula", null, formula);
        if (aceita) await grava; else await Recusa(ViolaCheck, grava);
    }

    [Fact]
    public async Task Item_recusa_origem_fora_do_enum()
    {
        await using var c = await ContextoAsync();
        var f = await FichaVigente(c);
        await Recusa(PostgresErrorCodes.InvalidTextRepresentation, NovoItem(c, f, "extra", null, "fixo", 1m, null));
        await Recusa(PostgresErrorCodes.InvalidTextRepresentation, NovoItem(c, f, "base", null, "variavel", 1m, null));
    }

    [Fact]
    public async Task Item_exige_opcao_so_quando_a_origem_e_opcao_e_quantidade_positiva()
    {
        await using var c = await ContextoAsync();
        var f = await FichaVigente(c);
        var o = await NovaOpcao(c);
        await NovoItem(c, f, "opcao", o, "fixo", 0.001m, null);
        await Recusa(ViolaCheck, NovoItem(c, f, "opcao", null, "fixo", 1m, null));
        await Recusa(ViolaCheck, NovoItem(c, f, "base", o, "fixo", 1m, null));
        await Recusa(ViolaCheck, NovoItem(c, f, "base", null, "fixo", 0m, null));
        await Recusa(ViolaCheck, NovoItem(c, f, "base", null, "fixo", -1m, null));
    }

    [Fact]
    public async Task Item_some_com_a_ficha_mas_nao_deixa_apagar_insumo_em_uso()
    {
        await using var c = await ContextoAsync();
        var f = await FichaVigente(c);
        await NovoItem(c, f, "base", null, "fixo", 1m, null);
        await Recusa(PostgresErrorCodes.ForeignKeyViolation, Sql(c, $"DELETE FROM insumo"));
        await Sql(c, $"DELETE FROM ficha_tecnica_item");
        await NovoItem(c, f, "base", null, "fixo", 1m, null);
        await Sql(c, $"DELETE FROM ficha_tecnica");
        Assert.Equal(0, await c.FichaItens.CountAsync());
    }

    [Fact]
    public async Task Entidades_do_catalogo_gravam_com_versao_e_filtro_de_exclusao_logica()
    {
        await using var c = await ContextoAsync();
        var agora = DateTimeOffset.UtcNow;
        var modelo = new Modelo(Papel, "Agenda", "Texto", "agenda", "wire-o", new MedidasModelo(145m, 215m, 140m, 200m, 96, 1.9m, 16, 8m, 2.5m, 20m, 3m, 190m, null), 55.5m, 7, null, agora);
        c.Add(modelo);
        c.Add(new FichaTecnica(modelo.Id, 1, true, null, null, agora));
        await c.SaveChangesAsync();

        modelo.Excluir(null, agora);
        await c.SaveChangesAsync();

        Assert.Equal(1, await c.Modelos.CountAsync());
        Assert.Equal(2, await c.Modelos.IgnoreQueryFilters().CountAsync());
        Assert.Equal(2, await c.Modelos.IgnoreQueryFilters().Where(m => m.Nome == "Agenda").Select(m => m.Versao).SingleAsync());
        Assert.Equal(55.5m, await c.Modelos.IgnoreQueryFilters().Where(m => m.Nome == "Agenda").Select(m => m.PrecoBase).SingleAsync());
    }

    [Fact]
    public async Task Versao_da_ficha_desatualizada_e_recusada_e_versao_zero_tambem()
    {
        await using var c = await ContextoAsync();
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO modelo (papel_id, nome, preco_base, versao) VALUES ({Papel}, 'V', 1, 0)"));
        await Recusa(ViolaCheck, Sql(c, $"INSERT INTO ficha_tecnica (modelo_id, numero, versao) VALUES ({Modelo}, 1, 0)"));

        var ficha = new FichaTecnica(Modelo, 1, false, null, null, DateTimeOffset.UtcNow);
        c.Add(ficha);
        await c.SaveChangesAsync();
        await Sql(c, $"UPDATE ficha_tecnica SET versao = versao + 1");
        ficha.Excluir(null, DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => c.SaveChangesAsync());
    }

    [Fact]
    public async Task Migracao_do_catalogo_aplica_e_reverte_ate_a_inicial_e_ate_os_cadastros()
    {
        await using var c = await ContextoAsync(vazio: true);
        var migrador = c.GetService<IMigrator>();
        const string tabelas = "SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'public' AND table_name IN ('papel','modelo','parte','opcao','incompatibilidade','dependencia','area_personalizavel','fonte','area_fonte','ficha_tecnica','ficha_tecnica_item')";
        const string tipos = "SELECT count(*)::int AS \"Value\" FROM pg_type WHERE typname IN ('permissao_parte','face_peca','tipo_area','origem_consumo','tipo_consumo')";
        Task<int> Conta(string sql) => c.Database.SqlQuery<int>(FormattableStringFactory.Create(sql)).SingleAsync();

        // DELETE e não TRUNCATE CASCADE: o cascade chegaria ao livro de estoque, que só aceita inclusão.
        await c.Database.ExecuteSqlRawAsync("DELETE FROM ficha_tecnica; DELETE FROM modelo; DELETE FROM papel; DELETE FROM insumo;");
        Assert.Equal((11, 5), (await Conta(tabelas), await Conta(tipos)));

        await migrador.MigrateAsync("20261220172307_Cadastros");
        Assert.Equal((0, 0), (await Conta(tabelas), await Conta(tipos)));

        await migrador.MigrateAsync("20261220161333_Inicial");
        await migrador.MigrateAsync();
        Assert.Equal((11, 5), (await Conta(tabelas), await Conta(tipos)));
    }
}
