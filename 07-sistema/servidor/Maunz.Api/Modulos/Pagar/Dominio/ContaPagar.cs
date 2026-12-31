using System.Text.RegularExpressions;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Pagar.Dominio;

/// <summary>Uma parcela a pagar: despesa lançada à mão ou gerada pelo recebimento de uma compra (RN90). Não se apaga: cancela.</summary>
public sealed partial class ContaPagar : RegistroComRastro
{
    public const int MaximoDeParcelas = 48;

    private ContaPagar() { }

    public ContaPagar(Guid? fornecedorId, Guid? compraId, Guid categoriaId, string descricao, short parcela, short totalParcelas,
        decimal valor, DateOnly vencimento, DateTimeOffset agora)
    {
        FornecedorId = fornecedorId;
        CompraId = compraId;
        CategoriaId = categoriaId;
        Descricao = descricao;
        Parcela = parcela;
        TotalParcelas = totalParcelas;
        Valor = valor;
        Vencimento = vencimento;
        Criar(null, agora);
    }

    public Guid? FornecedorId { get; private set; }
    public Guid? CompraId { get; private set; }
    public Guid CategoriaId { get; private set; }
    public string Descricao { get; private set; } = "";
    public short Parcela { get; private set; }
    public short TotalParcelas { get; private set; }
    public decimal Valor { get; private set; }
    public DateOnly Vencimento { get; private set; }
    public DateTimeOffset? CanceladaEm { get; private set; }

    public void Atualizar(Guid? fornecedorId, Guid categoriaId, string descricao, decimal valor, DateOnly vencimento, DateTimeOffset agora)
    {
        FornecedorId = fornecedorId;
        CategoriaId = categoriaId;
        Descricao = descricao;
        Valor = valor;
        Vencimento = vencimento;
        Alterar(null, agora);
    }

    public void Cancelar(DateTimeOffset agora)
    {
        CanceladaEm = agora;
        Alterar(null, agora);
    }

    /// <summary>Divide em parcelas iguais; os centavos que sobram vão na última.</summary>
    public static decimal[] Dividir(decimal total, int parcelas)
    {
        var cada = Math.Floor(total * 100 / parcelas) / 100;
        var valores = Enumerable.Repeat(cada, parcelas).ToArray();
        valores[^1] = total - cada * (parcelas - 1);
        return valores;
    }

    /// <summary>A condição do fornecedor é texto livre: vale o primeiro prazo em dias ("28 dias", "30/60"); sem ele, o dia do recebimento.</summary>
    public static DateOnly VencimentoSugerido(string? condicao, DateOnly recebidoEm) =>
        condicao is not null && Prazo().Match(condicao) is { Success: true } achado
            ? recebidoEm.AddDays(int.Parse(achado.Groups[1].Value))
            : recebidoEm;

    [GeneratedRegex(@"^\D*?(\d{1,3})\s*(?:dias\b|ddl\b|/|$)", RegexOptions.IgnoreCase)]
    private static partial Regex Prazo();
}
