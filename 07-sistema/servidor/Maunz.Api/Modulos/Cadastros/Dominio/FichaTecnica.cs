namespace Maunz.Api.Modulos.Cadastros.Dominio;

/// <summary>Quando o consumo acontece (enum <c>origem_consumo</c>): em toda peça do modelo ou só quando o cliente escolhe a opção.</summary>
public enum OrigemConsumo { Base, Opcao }

/// <summary>Como a quantidade é dada (enum <c>tipo_consumo</c>): valor fixo ou fórmula nomeada do sistema.</summary>
public enum TipoConsumo { Fixo, Formula }

/// <summary>Quanto de cada insumo um modelo consome. Mudar a ficha cria outra; só uma vale por modelo.</summary>
public sealed class FichaTecnica : RegistroRastreado
{
    private FichaTecnica() { }

    public FichaTecnica(Guid modeloId, short numero, bool vigente, string? observacao, Guid? usuarioId, DateTimeOffset agora)
    {
        ModeloId = modeloId;
        Numero = numero;
        Vigente = vigente;
        Observacao = observacao;
        Criar(usuarioId, agora);
    }

    public Guid ModeloId { get; private set; }
    public short Numero { get; private set; }
    public bool Vigente { get; private set; }
    public string? Observacao { get; private set; }

    /// <summary>Liga ou desliga a vigência. Só isso muda numa ficha; os itens e a observação nunca.</summary>
    public void DefinirVigente(bool vigente, DateTimeOffset agora)
    {
        Vigente = vigente;
        Alterar(null, agora);
    }
}

/// <summary>Uma linha da ficha. Fixo traz <c>Quantidade</c>; fórmula traz o nome da fórmula, que nunca é texto avaliado.</summary>
public sealed class FichaTecnicaItem(Guid id, Guid fichaId, Guid insumoId, OrigemConsumo origem, Guid? opcaoId, TipoConsumo tipoConsumo, decimal? quantidade, string? formula)
{
    public Guid Id { get; private set; } = id;
    public Guid FichaId { get; private set; } = fichaId;
    public Guid InsumoId { get; private set; } = insumoId;
    public OrigemConsumo Origem { get; private set; } = origem;
    public Guid? OpcaoId { get; private set; } = opcaoId;
    public TipoConsumo TipoConsumo { get; private set; } = tipoConsumo;
    public decimal? Quantidade { get; private set; } = quantidade;
    public string? Formula { get; private set; } = formula;
}
