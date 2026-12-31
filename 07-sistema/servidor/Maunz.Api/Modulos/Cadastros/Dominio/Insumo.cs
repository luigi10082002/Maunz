namespace Maunz.Api.Modulos.Cadastros.Dominio;

/// <summary>Unidade de compra e de consumo. O nome em snake_case é o valor do enum <c>unidade_medida</c> no banco.</summary>
public enum UnidadeMedida
{
    Un,
    M,
    G,
    Kg,
    Folha,
}

/// <summary>Material usado na produção.</summary>
public sealed class Insumo : RegistroRastreado
{
    private Insumo() { }

    public Insumo(string nome, UnidadeMedida unidade, decimal custoUnitario, decimal estoqueMinimo, Guid? usuarioId, DateTimeOffset agora)
    {
        Nome = nome;
        Unidade = unidade;
        CustoUnitario = custoUnitario;
        EstoqueMinimo = estoqueMinimo;
        Criar(usuarioId, agora);
    }

    public string Nome { get; private set; } = "";
    public UnidadeMedida Unidade { get; private set; }
    public decimal CustoUnitario { get; private set; }
    public decimal EstoqueMinimo { get; private set; }

    /// <summary>Troca os dados editáveis. Quem alterou e quando o rastro do SaveChanges anota.</summary>
    public void Atualizar(string nome, UnidadeMedida unidade, decimal custoUnitario, decimal estoqueMinimo, DateTimeOffset agora)
    {
        Nome = nome;
        Unidade = unidade;
        CustoUnitario = custoUnitario;
        EstoqueMinimo = estoqueMinimo;
        Alterar(null, agora);
    }

    /// <summary>O custo passa a ser o da última compra recebida (RN80).</summary>
    public void Comprado(decimal custoUnitario, bool fornecedorMudou, DateTimeOffset agora)
    {
        CustoUnitario = custoUnitario;
        // O último custo do fornecedor também sobe a versão: um PUT com a lista antiga recebe 409.
        if (fornecedorMudou) MarcarRelacao("fornecedores");
        Alterar(null, agora);
    }

    /// <summary>A lista de fornecedores mudou: sobe a versão e o rastro registra o "alterou".</summary>
    public void FornecedoresMudaram(DateTimeOffset agora)
    {
        MarcarRelacao("fornecedores");
        Alterar(null, agora);
    }
}

/// <summary>Um fornecedor que vende o insumo. Só um por insumo pode ser o preferido.</summary>
public sealed class InsumoFornecedor(Guid insumoId, Guid fornecedorId, string? codigoFornecedor, decimal? ultimoCusto, bool preferido, decimal quantidadePorEmbalagem = 1m)
{
    public Guid InsumoId { get; private set; } = insumoId;
    public Guid FornecedorId { get; private set; } = fornecedorId;
    public string? CodigoFornecedor { get; private set; } = codigoFornecedor;
    public decimal? UltimoCusto { get; private set; } = ultimoCusto;
    public bool Preferido { get; private set; } = preferido;

    /// <summary>Quanto vem em cada embalagem, na unidade do insumo (rolo de 10 m, resma de 500).</summary>
    public decimal QuantidadePorEmbalagem { get; private set; } = quantidadePorEmbalagem;

    public void Comprado(decimal custoUnitario) => UltimoCusto = custoUnitario;
}
