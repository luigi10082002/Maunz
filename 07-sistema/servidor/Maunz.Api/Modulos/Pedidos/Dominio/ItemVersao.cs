namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>Peça dentro de uma versão, com a cópia do catálogo no momento da escolha (RN18). Só <see cref="MontagemItem"/> cria.</summary>
public sealed class ItemVersao
{
    private ItemVersao() { }

    internal ItemVersao(Guid modeloId, short sequencia, short quantidade, string modeloCopia, string personalizacao,
        decimal grossuraMm, decimal? corteElasticoMm, decimal precoUnitario, IEnumerable<ItemOpcao> opcoes)
    {
        ModeloId = modeloId;
        Sequencia = sequencia;
        Quantidade = quantidade;
        ModeloCopia = modeloCopia;
        Personalizacao = personalizacao;
        GrossuraMm = grossuraMm;
        CorteElasticoMm = corteElasticoMm;
        PrecoUnitario = precoUnitario;
        _opcoes.AddRange(opcoes);
        // Sai da personalização para que toda cópia do item (envio, devolução, proposta) leve os vínculos.
        _arquivos.AddRange(PersonalizacaoGravada.Ler(personalizacao).ArquivoIds().Select(id => new ItemArquivo(id)));
    }

    /// <summary>A mesma peça, com a cópia e o preço que já tinha, para uma nova lista de itens.</summary>
    public ItemVersao Repetir(short sequencia) => new(ModeloId, sequencia, Quantidade, ModeloCopia, Personalizacao, GrossuraMm, CorteElasticoMm, PrecoUnitario,
        Opcoes.Select(o => new ItemOpcao(o.ParteCodigo, o.OpcaoId, o.NomeOpcao, o.Acrescimo, o.Valor)));

    /// <summary>A mesma peça, já com cópia e preço: o consumo congelado de uma vale para a outra.</summary>
    public bool MesmaPeca(ItemVersao outra) => (ModeloId, Quantidade, ModeloCopia, Personalizacao, PrecoUnitario)
        == (outra.ModeloId, outra.Quantidade, outra.ModeloCopia, outra.Personalizacao, outra.PrecoUnitario)
        && Opcoes.Select(o => o.OpcaoId).ToHashSet().SetEquals(outra.Opcoes.Select(o => o.OpcaoId));

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid VersaoId { get; private set; }
    public Guid ModeloId { get; private set; }
    public short Sequencia { get; private set; }
    public short Quantidade { get; private set; }
    /// <summary>JSON de <see cref="CopiaModelo"/>.</summary>
    public string ModeloCopia { get; private set; } = "{}";
    public string Personalizacao { get; private set; } = "{}";
    public decimal GrossuraMm { get; private set; }
    public decimal? CorteElasticoMm { get; private set; }
    public decimal PrecoUnitario { get; private set; }

    private readonly List<ItemOpcao> _opcoes = [];
    public IReadOnlyList<ItemOpcao> Opcoes => _opcoes;

    private readonly List<ItemArquivo> _arquivos = [];
    public IReadOnlyList<ItemArquivo> Arquivos => _arquivos;
}

/// <summary>Opção escolhida numa parte, com nome, acréscimo e aparência copiados.</summary>
public sealed class ItemOpcao(string parteCodigo, Guid opcaoId, string nomeOpcao, decimal acrescimo, string? valor)
{
    public Guid ItemId { get; private set; }
    public string ParteCodigo { get; private set; } = parteCodigo;
    public Guid OpcaoId { get; private set; } = opcaoId;
    public string NomeOpcao { get; private set; } = nomeOpcao;
    public decimal Acrescimo { get; private set; } = acrescimo;
    /// <summary>JSON da aparência no cadastro (cor, estampa, pauta). Nulo em pedido anterior à cópia.</summary>
    public string? Valor { get; private set; } = valor;
}

/// <summary>Arquivo usado pelo item: a foto de fundo e, depois, o arquivo de impressão.</summary>
public sealed class ItemArquivo(Guid arquivoId)
{
    public Guid ItemId { get; private set; }
    public Guid ArquivoId { get; private set; } = arquivoId;
}

/// <summary>Insumo que o item consome, gravado no aceite (RN39). Não muda depois.</summary>
public sealed class ItemConsumo(Guid itemId, Guid insumoId, decimal quantidade, decimal custoUnitario)
{
    public Guid ItemId { get; private set; } = itemId;
    public Guid InsumoId { get; private set; } = insumoId;
    public decimal Quantidade { get; private set; } = quantidade;
    public decimal CustoUnitario { get; private set; } = custoUnitario;
}
