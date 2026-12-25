using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Pedidos.Dominio;

/// <summary>
/// Como um item de rascunho está no catálogo de agora. <c>Motivo</c> diz por que ele não vale mais (e não entra no total);
/// nulo quando vale, e então <c>PrecoUnitario</c> é o recalculado
/// e <c>Atual</c> é a peça remontada com o catálogo de agora (a que o envio congela). <c>Fixas</c> são as escolhas que o servidor preenche sozinho.
/// </summary>
public sealed record AvaliacaoDoItem(decimal PrecoUnitario, string? Motivo, bool ModeloDisponivel, IReadOnlySet<Guid> Fixas, ItemVersao? Atual = null)
{
    /// <summary>O rascunho segue o catálogo atual até o envio. <paramref name="catalogo"/> nulo é modelo fora do catálogo.</summary>
    public static AvaliacaoDoItem De(ItemVersao item, CatalogoDoModelo? catalogo)
    {
        if (catalogo is null) return new(item.PrecoUnitario, "Este modelo saiu do catálogo.", false, new HashSet<Guid>());

        var fixas = catalogo.Partes.Where(p => p.Permissao == PermissaoParte.Fixa).ToDictionary(p => p.Codigo, p => p.Id);
        var escolhidas = item.Opcoes.Where(o => !fixas.ContainsKey(o.ParteCodigo)).ToList();
        var daFixa = item.Opcoes.Where(o => fixas.ContainsKey(o.ParteCodigo)).Select(o => o.OpcaoId).ToHashSet();
        var ativas = catalogo.Opcoes.Where(o => o.Ativo).Select(o => o.Id).ToHashSet();
        var desativadas = escolhidas.Where(o => !ativas.Contains(o.OpcaoId))
            .Select(o => $"A opção {o.NomeOpcao} foi desativada na parte {catalogo.Partes.FirstOrDefault(p => p.Codigo == o.ParteCodigo)?.Nome ?? o.ParteCodigo}.")
            .ToList();
        if (desativadas.Count > 0) return new(item.PrecoUnitario, string.Join(" ", desativadas), true, daFixa);

        var (atual, erros) = MontagemItem.Montar(catalogo, item.Sequencia, item.Quantidade, [.. escolhidas.Select(o => o.OpcaoId)], item.Personalizacao);
        return atual is null
            ? new(item.PrecoUnitario, string.Join(" ", erros.Select(e => e.Mensagem).Distinct()), true, daFixa)
            : new(atual.PrecoUnitario, null, true, daFixa, atual);
    }

    /// <summary>Total do rascunho: só os itens que ainda valem, pelo preço de agora, mais o ajuste.</summary>
    public static decimal Total(IEnumerable<(AvaliacaoDoItem Avaliacao, int Quantidade)> itens, decimal ajuste) =>
        Precos.Total(itens.Where(i => i.Avaliacao.Motivo is null).Select(i => (i.Avaliacao.PrecoUnitario, i.Quantidade)), ajuste) ?? 0m;
}
