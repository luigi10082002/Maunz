namespace Maunz.Api.Modulos.Cadastros.Dominio;

/// <summary>Resumo de uma parte para decidir se o modelo pode aparecer ao cliente.</summary>
public sealed record ParteParaPublicar(string Nome, PermissaoParte Permissao, int OpcoesAtivas, bool TemPadraoAtivo, AreaParaPublicar? Area,
    IReadOnlyList<string>? SemAparencia = null);

public sealed record AreaParaPublicar(TipoArea Tipo, int Fontes);

/// <summary>Regra de publicação: o que ainda falta para o cliente poder personalizar o modelo. Função pura.</summary>
public static class PublicacaoModelo
{
    /// <summary>Tudo o que falta, uma frase por item; lista vazia quer dizer que pode publicar.</summary>
    public static IReadOnlyList<string> Faltas(IReadOnlyList<ParteParaPublicar> partes)
    {
        var faltas = new List<string>();
        if (partes.Count == 0) faltas.Add("Cadastre ao menos uma parte.");
        foreach (var p in partes)
        {
            if (p.Permissao == PermissaoParte.Lista)
            {
                if (p.OpcoesAtivas == 0) faltas.Add($"A parte \"{p.Nome}\" precisa de ao menos uma opção ativa.");
                else if (!p.TemPadraoAtivo) faltas.Add($"A parte \"{p.Nome}\" precisa de uma opção padrão ativa.");
            }
            if (p.Permissao == PermissaoParte.Livre && p.Area is null) faltas.Add($"A parte \"{p.Nome}\" precisa de uma área personalizável.");
            if (p.Area is { Tipo: TipoArea.Texto, Fontes: 0 }) faltas.Add($"A área de texto da parte \"{p.Nome}\" precisa de ao menos uma fonte.");
            foreach (var opcao in p.SemAparencia ?? []) faltas.Add($"A opção \"{opcao}\" da parte \"{p.Nome}\" não diz como aparece no 3D.");
        }
        return faltas;
    }
}
