using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;
using Maunz.Api.Modulos.Pedidos.Dominio;

namespace Maunz.Api.Testes;

/// <summary>Regras do pedido (S4 P1): situações, preço e montagem do item. Sem banco.</summary>
public sealed class PedidosDominioTestes
{
    private static readonly DateTimeOffset Agora = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);

    /// <summary>Todas as condições atendidas, para sobrar só a tabela 7.2.</summary>
    private static readonly CondicoesDaMudanca Tudo = new(true, true, true, true, false, true, "motivo");

    private static CondicoesDaMudanca Para(StatusPedido para) => para == StatusPedido.AguardandoSinal ? Tudo with { SinalCoberto = false } : Tudo;

    // CA83: os 64 pares, um a um. Vindo de sinal pago, "aguardando sinal" só vale sem o sinal coberto.
    [Fact]
    public void Somente_as_mudancas_da_tabela_7_2_sao_aceitas()
    {
        string[] tabela =
        [
            "Rascunho>Enviado", "Rascunho>Cancelado", "Enviado>Rascunho", "Enviado>AguardandoSinal", "Enviado>Cancelado", "AguardandoSinal>SinalPago", "AguardandoSinal>Cancelado",
            "SinalPago>AguardandoSinal", "SinalPago>EmProducao", "SinalPago>Cancelado", "EmProducao>Pronto", "Pronto>Entregue",
        ];
        var aceitas = from de in Enum.GetValues<StatusPedido>()
                      from para in Enum.GetValues<StatusPedido>()
                      let condicoes = de == StatusPedido.SinalPago ? Para(para) : Tudo
                      where Situacoes.Recusa(de, para, QuemMuda.Papeleiro, condicoes) is null
                      select $"{de}>{para}";

        Assert.Equal(tabela.Order(), aceitas.Order());
    }

    [Fact]
    public void Cliente_so_envia_e_cancela_o_enviado()
    {
        var aceitas = from de in Enum.GetValues<StatusPedido>()
                      from para in Enum.GetValues<StatusPedido>()
                      where Situacoes.Recusa(de, para, QuemMuda.Cliente, Tudo) is null
                      select (de, para);

        Assert.Equal([(StatusPedido.Rascunho, StatusPedido.Enviado), (StatusPedido.Rascunho, StatusPedido.Cancelado), (StatusPedido.Enviado, StatusPedido.Cancelado)], aceitas.OrderBy(x => x));
    }

    [Theory]
    [InlineData(StatusPedido.Rascunho, StatusPedido.Enviado)]
    [InlineData(StatusPedido.Rascunho, StatusPedido.Cancelado)]
    [InlineData(StatusPedido.Enviado, StatusPedido.Rascunho)]
    [InlineData(StatusPedido.Enviado, StatusPedido.AguardandoSinal)]
    [InlineData(StatusPedido.Enviado, StatusPedido.Cancelado)]
    [InlineData(StatusPedido.AguardandoSinal, StatusPedido.SinalPago)]
    [InlineData(StatusPedido.AguardandoSinal, StatusPedido.Cancelado)]
    [InlineData(StatusPedido.SinalPago, StatusPedido.EmProducao)]
    [InlineData(StatusPedido.SinalPago, StatusPedido.Cancelado)]
    [InlineData(StatusPedido.Pronto, StatusPedido.Entregue)]
    public void Sem_a_condicao_a_mudanca_e_recusada(StatusPedido de, StatusPedido para) =>
        Assert.NotNull(Situacoes.Recusa(de, para, QuemMuda.Papeleiro, new CondicoesDaMudanca(Motivo: "  ")));

    [Fact]
    public void Producao_espera_a_solicitacao_e_cliente_tambem_informa_o_motivo_do_cancelamento()
    {
        Assert.NotNull(Situacoes.Recusa(StatusPedido.SinalPago, StatusPedido.EmProducao, QuemMuda.Papeleiro, Tudo with { SolicitacaoAberta = true }));
        Assert.NotNull(Situacoes.Recusa(StatusPedido.Enviado, StatusPedido.Cancelado, QuemMuda.Cliente, new()));
    }

    [Fact]
    public void Estorno_so_volta_a_aguardar_quando_o_sinal_deixa_de_estar_coberto()
    {
        string? Estorno(bool coberto) =>
            Situacoes.Recusa(StatusPedido.SinalPago, StatusPedido.AguardandoSinal, QuemMuda.Papeleiro, new(SinalCoberto: coberto));

        Assert.Equal("O sinal continua coberto.", Estorno(true));
        Assert.Null(Estorno(false));
    }

    // CA83
    [Fact]
    public void Mudanca_recusada_nao_altera_o_pedido_nem_gera_historico()
    {
        var pedido = new Pedido(Guid.NewGuid(), CanalPedido.Site, null, Agora);

        var (historico, recusa) = pedido.MudarSituacao(StatusPedido.Pronto, QuemMuda.Papeleiro, Tudo, null, Agora);

        Assert.Null(historico);
        Assert.NotNull(recusa);
        Assert.Equal((StatusPedido.Rascunho, 1), (pedido.Status, pedido.Versao));
    }

    [Fact]
    public void Mudanca_aceita_gera_historico_e_marca_fechamento()
    {
        var pedido = new Pedido(Guid.NewGuid(), CanalPedido.Balcao, null, Agora);
        Assert.Null(pedido.HistoricoDaCriacao().De);

        pedido.MudarSituacao(StatusPedido.Enviado, QuemMuda.Cliente, Tudo, null, Agora);
        var (historico, _) = pedido.MudarSituacao(StatusPedido.AguardandoSinal, QuemMuda.Papeleiro, Tudo with { Motivo = null }, null, Agora.AddDays(1));

        Assert.Equal((StatusPedido.Enviado, StatusPedido.AguardandoSinal, null), (historico!.De, historico.Para, historico.Observacao));
        Assert.Equal((Agora.AddDays(1), 3), (pedido.FechadoEm, pedido.Versao));
    }

    // RN02 e RN56
    [Theory]
    [InlineData(49.90, new[] { 5.00, 3.50 }, 58.40)]
    [InlineData(49.90, new[] { -10.00 }, 39.90)]
    [InlineData(10.00, new[] { -25.00 }, 0)]
    [InlineData(10.00, new[] { 0.005 }, 10.01)]
    [InlineData(10.00, new[] { 0.0049 }, 10.00)]
    public void Preco_unitario_soma_acrescimos_arredonda_e_nao_fica_negativo(double precoBase, double[] acrescimos, double esperado) =>
        Assert.Equal((decimal)esperado, Precos.Unitario((decimal)precoBase, acrescimos.Select(a => (decimal)a)));

    [Fact]
    public void Total_multiplica_pela_quantidade_soma_o_ajuste_e_recusa_negativo()
    {
        Assert.Equal(125.00m, Precos.Total([(40m, 3), (10m, 1)], -5m));
        Assert.Equal(0m, Precos.Total([(10m, 1)], -10m));
        Assert.Null(Precos.Total([(10m, 1)], -10.01m));
    }

    [Fact]
    public void Centavos_sao_arredondados_em_cada_item_e_no_ajuste()
    {
        // Duas linhas de 10,004 aparecem como 10,00 cada: o total é 20,00, e não 20,01.
        Assert.Equal(20.00m, Precos.Total([(10.004m, 1), (10.004m, 1)], 0m));
        Assert.Equal(30.00m, Precos.Total([(10.004m, 3)], 0m));
        Assert.Equal(9.99m, Precos.Total([(10m, 1)], -0.005m));
        Assert.Equal(10.00m, Precos.Total([(10m, 1)], -0.0049m));
        Assert.Null(Precos.Total([(0m, 1)], -0.005m));
    }

    /// <summary>Um A5 com cor (fixa), acabamento (obrigatório) e os adicionais elástico e tag (a tag exige o elástico e não vai com o fosco).</summary>
    private sealed class Catalogo
    {
        public Modelo Modelo { get; }
        public Papel Papel { get; } = new(Guid.NewGuid(), "Sulfite 90 g", 90, 0.11m);
        public List<Parte> Partes { get; } = [];
        public Opcao Preto { get; }
        public Opcao Azul { get; }
        public Opcao Brilho { get; }
        public Opcao Fosco { get; }
        public Opcao Elastico { get; }
        public Opcao SemElastico { get; }
        public Opcao Tag { get; }
        public List<FichaTecnicaItem> Ficha { get; } = [];

        public Catalogo()
        {
            var medidas = new MedidasModelo(145m, 215m, 140m, 210m, 96, 1.9m, 16, 8m, 2.5m, 20m, 3m, 190m, 10m);
            Modelo = new(Papel.Id, "A5", null, "caderno", "wire-o", medidas, 49.90m, 7, null, Agora);
            (Preto, Azul) = Duas(Parte("cor", PermissaoParte.Fixa, true), "Preto", 0m, "Azul", 4m);
            (Brilho, Fosco) = Duas(Parte("acabamento", PermissaoParte.Lista, true), "Brilho", 0m, "Fosco", -2m);
            var elastico = Parte("elastico", PermissaoParte.Lista, false);
            Elastico = Nova(elastico, "Azul escuro", 6m, false);
            SemElastico = Nova(elastico, "Sem elástico", 0m, false);
            Ficha.Add(Consumo(Elastico));
            Tag = Nova(Parte("tag", PermissaoParte.Lista, false), "Tag espelhada", 3m, false);
        }

        public Opcao Miolo(string nome, string valor)
        {
            var opcao = new Opcao(Guid.NewGuid(), Parte("miolo", PermissaoParte.Lista, false).Id, nome, valor, 0m, false, true, 0);
            _opcoes.Add(opcao);
            return opcao;
        }

        /// <summary>Linha de ficha pela fórmula do corte: na base, ou só com a opção.</summary>
        public static FichaTecnicaItem Consumo(Opcao? opcao) => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            opcao is null ? OrigemConsumo.Base : OrigemConsumo.Opcao, opcao?.Id, TipoConsumo.Formula, null, CorteElastico.Nome);

        private Parte Parte(string codigo, PermissaoParte permissao, bool obrigatoria)
        {
            var parte = new Parte(Guid.NewGuid(), Modelo.Id, codigo, codigo, permissao, obrigatoria, (short)Partes.Count);
            Partes.Add(parte);
            return parte;
        }

        private readonly List<Opcao> _opcoes = [];
        private Opcao Nova(Parte parte, string nome, decimal acrescimo, bool padrao)
        {
            var opcao = new Opcao(Guid.NewGuid(), parte.Id, nome, "{}", acrescimo, padrao, true, 0);
            _opcoes.Add(opcao);
            return opcao;
        }

        private (Opcao, Opcao) Duas(Parte parte, string a, decimal pa, string b, decimal pb) => (Nova(parte, a, pa, true), Nova(parte, b, pb, false));

        public (ItemVersao? Item, IReadOnlyList<ErroCampo> Erros) Montar(params Opcao[] escolhidas) => MontagemItem.Montar(
            new(Modelo, Papel, Partes, _opcoes, [], [new Incompatibilidade(Guid.NewGuid(), Tag.Id, Fosco.Id, "Tag não vai com fosco.")], [new Dependencia(Tag.Id, Elastico.Id)], Ficha),
            1, 2, [.. escolhidas.Select(o => o.Id)]);
    }

    // CA84: o preço não é entrada da montagem; sai do catálogo.
    [Fact]
    public void Item_calcula_preco_grossura_e_corte_do_elastico()
    {
        var c = new Catalogo();

        var (item, erros) = c.Montar(c.Brilho, c.Elastico);

        Assert.Empty(erros);
        Assert.Equal((55.90m, 14.36m, 273.7m), (item!.PrecoUnitario, item.GrossuraMm, item.CorteElasticoMm));
        Assert.Equal(["cor", "acabamento", "elastico"], item.Opcoes.Select(o => o.ParteCodigo));
    }

    // CA27: a opção da parte "miolo" troca o papel, e a grossura e o corte acompanham.
    [Fact]
    public void Opcao_do_miolo_troca_o_papel_da_grossura_e_do_corte()
    {
        var c = new Catalogo();
        var fino = c.Miolo("75 g", """{"gramatura":75,"folhaMm":0.1}""");

        var (item, erros) = c.Montar(c.Brilho, c.Elastico, fino);

        Assert.Empty(erros);
        Assert.Equal((13.4m, 271.8m), (item!.GrossuraMm, Math.Round(item.CorteElasticoMm!.Value, 1)));
        Assert.Contains("\"gramatura\":75", item.ModeloCopia);
    }

    [Fact]
    public void Corte_do_elastico_vem_da_ficha_vigente_e_nao_do_nome_da_parte()
    {
        var c = new Catalogo();
        decimal? Corte(params Opcao[] adicionais) => c.Montar([c.Brilho, .. adicionais]).Item!.CorteElasticoMm;

        Assert.Equal(273.7m, Corte(c.Elastico)); // opção que a ficha cita
        Assert.Null(Corte(c.SemElastico)); // outra opção da mesma parte
        Assert.Null(Corte());

        c.Ficha.Clear();
        c.Ficha.Add(Catalogo.Consumo(null));
        Assert.Equal(273.7m, Corte(c.SemElastico)); // na base, sempre
        Assert.Equal(273.7m, Corte());

        c.Ficha.Clear(); // sem ficha vigente
        var item = c.Montar(c.Brilho, c.Elastico).Item!;
        Assert.Equal((null, 14.36m), (item.CorteElasticoMm, item.GrossuraMm));

        // Parte "elastico" escolhida, mas a ficha só a consome em quantidade fixa.
        c.Ficha.Add(new FichaTecnicaItem(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), OrigemConsumo.Opcao, c.Elastico.Id, TipoConsumo.Fixo, 1m, null));
        Assert.Null(Corte(c.Elastico));
    }

    // RN18
    [Fact]
    public void Item_guarda_copia_que_nao_muda_com_o_catalogo()
    {
        var c = new Catalogo();
        var item = c.Montar(c.Fosco).Item!;

        c.Fosco.Atualizar("Outro nome", "{}", 99m, false, true, 0);
        c.Modelo.Atualizar(c.Papel.Id, "Novo", null, "caderno", "wire-o", c.Modelo.Medidas() with { Folhas = 10 }, 500m, 7, false, Agora);

        var copia = JsonSerializer.Deserialize<CopiaModelo>(item.ModeloCopia, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        Assert.Equal(("A5", 49.90m, (short)96, 0.11m), (copia.Nome, copia.PrecoBase, copia.Medidas.Folhas, copia.Papel.EspessuraFolhaMm));
        var opcao = item.Opcoes.Single(o => o.ParteCodigo == "acabamento");
        Assert.Equal(("Fosco", -2m, 47.90m), (opcao.NomeOpcao, opcao.Acrescimo, item.PrecoUnitario));
    }

    // BUG28: a cópia leva o valor (cor, estampa...) da opção, e repetir o item o mantém.
    [Fact]
    public void montagem_copia_a_aparencia_da_opcao()
    {
        var c = new Catalogo();
        const string valor = """{"cor":"#1f4e9c"}""";
        c.Fosco.Atualizar("Fosco", valor, -2m, false, true, 0);
        var item = c.Montar(c.Fosco).Item!;

        c.Fosco.Atualizar("Fosco", """{"cor":"#c0392b"}""", -2m, false, true, 0);

        Assert.Equal(valor, item.Opcoes.Single(o => o.ParteCodigo == "acabamento").Valor);
        Assert.Equal(valor, item.Repetir(2).Opcoes.Single(o => o.ParteCodigo == "acabamento").Valor);
    }

    // RN01 e RN29
    [Fact]
    public void Escolhas_fora_das_regras_sao_recusadas()
    {
        var c = new Catalogo();
        static void Recusa((ItemVersao? Item, IReadOnlyList<ErroCampo> Erros) r, string campo)
        {
            Assert.Null(r.Item);
            Assert.Contains(r.Erros, e => e.Campo == campo);
        }

        Recusa(c.Montar(), "opcoes.acabamento"); // obrigatória sem escolha
        Recusa(c.Montar(c.Brilho, c.Fosco), "opcoes.acabamento"); // duas na mesma parte
        Recusa(c.Montar(c.Brilho, c.Azul), "opcoes.cor"); // parte fixa
        Recusa(c.Montar(c.Brilho, c.Tag), "opcoes"); // tag sem elástico
        Recusa(c.Montar(c.Fosco, c.Elastico, c.Tag), "opcoes"); // incompatíveis
        c.Brilho.Desativar();
        Recusa(c.Montar(c.Brilho), "opcoes"); // desativada
    }

    [Fact]
    public void Versao_soma_os_itens_e_recusa_total_negativo()
    {
        var c = new Catalogo();
        var item = c.Montar(c.Brilho).Item!;

        Assert.Equal(89.80m, PedidoVersao.Montar(Guid.NewGuid(), 1, Guid.NewGuid(), -10m, [item], Agora)!.Total);
        Assert.Null(PedidoVersao.Montar(Guid.NewGuid(), 1, Guid.NewGuid(), -100m, [item], Agora));
    }

    [Theory]
    [InlineData("2026-12-25", 1, "2026-12-26")]
    [InlineData("2026-12-25", 15, "2027-01-09")]
    [InlineData("2028-02-28", 1, "2028-02-29")]
    public void Entrega_conta_o_prazo_em_dias_corridos_a_partir_do_pagamento(string pagamento, short prazo, string entrega) =>
        Assert.Equal(DateOnly.Parse(entrega), Pedido.EntregaAPartirDe(DateOnly.Parse(pagamento), prazo));

    [Fact]
    public void No_aceite_so_o_sinal_zero_ja_define_a_entrega()
    {
        var aceite = new DateOnly(2027, 1, 9);

        Assert.Equal(new DateOnly(2027, 1, 24), Pedido.EntregaNoAceite(Precos.Sinal(80m, 0m), aceite, 15));
        Assert.Null(Pedido.EntregaNoAceite(Precos.Sinal(80m, 50m), aceite, 15));
    }
}
