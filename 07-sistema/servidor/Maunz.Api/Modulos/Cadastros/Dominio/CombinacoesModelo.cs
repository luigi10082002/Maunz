namespace Maunz.Api.Modulos.Cadastros.Dominio;

public sealed record IncompatibilidadeProposta(Guid OpcaoAId, Guid OpcaoBId, string Mensagem);

public sealed record DependenciaProposta(Guid OpcaoId, Guid RequerOpcaoId);

/// <summary>Erro apontando o campo (ex.: "dependencias[2].requerOpcaoId").</summary>
public sealed record ErroCampo(string Campo, string Mensagem);

/// <summary>Regras das combinações entre opções de um modelo. Funções puras, sem banco.</summary>
public static class CombinacoesModelo
{
    /// <summary>Ordem dos bytes do uuid, a mesma do PostgreSQL (o CompareTo do Guid do .NET compara por campos e não bate).</summary>
    public static int Comparar(Guid a, Guid b) => a.ToByteArray(bigEndian: true).AsSpan().SequenceCompareTo(b.ToByteArray(bigEndian: true));

    /// <summary>O par com a opção de menor id primeiro, como o banco exige (A &lt; B).</summary>
    public static (Guid A, Guid B) Ordenar(Guid x, Guid y) => Comparar(x, y) <= 0 ? (x, y) : (y, x);

    /// <summary>
    /// Confere as listas inteiras: opções do próprio modelo, nenhuma ligada a ela mesma, pares sem repetição (A-B igual a B-A)
    /// e dependências sem ciclo, direto ou por cadeia. Devolve um erro por problema, na ordem das listas.
    /// </summary>
    public static IReadOnlyList<ErroCampo> Validar(IReadOnlySet<Guid> opcoesDoModelo,
        IReadOnlyList<IncompatibilidadeProposta> incompatibilidades, IReadOnlyList<DependenciaProposta> dependencias)
    {
        var erros = new List<ErroCampo>();
        var pares = new HashSet<(Guid, Guid)>();
        for (var i = 0; i < incompatibilidades.Count; i++)
        {
            var (a, b) = (incompatibilidades[i].OpcaoAId, incompatibilidades[i].OpcaoBId);
            var campo = $"incompatibilidades[{i}]";
            var antes = erros.Count;
            if (!opcoesDoModelo.Contains(a)) erros.Add(new($"{campo}.opcaoAId", "A opção não existe neste modelo."));
            if (!opcoesDoModelo.Contains(b)) erros.Add(new($"{campo}.opcaoBId", "A opção não existe neste modelo."));
            if (a == b) erros.Add(new($"{campo}.opcaoBId", "Escolha duas opções diferentes."));
            if (erros.Count == antes && !pares.Add(Ordenar(a, b))) erros.Add(new(campo, "Este par já está na lista (A com B é o mesmo que B com A)."));
        }

        var requer = new Dictionary<Guid, List<Guid>>();
        var vistas = new HashSet<(Guid, Guid)>();
        for (var i = 0; i < dependencias.Count; i++)
        {
            var (de, para) = (dependencias[i].OpcaoId, dependencias[i].RequerOpcaoId);
            var campo = $"dependencias[{i}]";
            var antes = erros.Count;
            if (!opcoesDoModelo.Contains(de)) erros.Add(new($"{campo}.opcaoId", "A opção não existe neste modelo."));
            if (!opcoesDoModelo.Contains(para)) erros.Add(new($"{campo}.requerOpcaoId", "A opção exigida não existe neste modelo."));
            if (de == para) erros.Add(new($"{campo}.requerOpcaoId", "Uma opção não pode depender dela mesma."));
            if (erros.Count != antes) continue;
            if (!vistas.Add((de, para))) { erros.Add(new(campo, "Esta dependência já está na lista.")); continue; }
            if (Alcanca(requer, para, de)) { erros.Add(new(campo, "A dependência fecha um ciclo entre as opções.")); continue; }
            if (!requer.TryGetValue(de, out var lista)) requer[de] = lista = [];
            lista.Add(para);
        }
        return erros;
    }

    /// <summary>
    /// Confere as opções escolhidas numa peça: nenhum par proibido junto e nenhuma opção sem aquela de que depende (RN29).
    /// </summary>
    public static IReadOnlyList<ErroCampo> ValidarEscolhas(IReadOnlySet<Guid> escolhidas,
        IReadOnlyList<IncompatibilidadeProposta> incompatibilidades, IReadOnlyList<DependenciaProposta> dependencias) =>
        [
            .. incompatibilidades.Where(i => escolhidas.Contains(i.OpcaoAId) && escolhidas.Contains(i.OpcaoBId))
                .Select(i => new ErroCampo("opcoes", i.Mensagem)),
            .. dependencias.Where(d => escolhidas.Contains(d.OpcaoId) && !escolhidas.Contains(d.RequerOpcaoId))
                .Select(_ => new ErroCampo("opcoes", "Uma das opções escolhidas depende de outra que não foi escolhida.")),
        ];

    /// <summary>Se, seguindo "requer", sai de <paramref name="inicio"/> e chega em <paramref name="alvo"/>.</summary>
    private static bool Alcanca(Dictionary<Guid, List<Guid>> requer, Guid inicio, Guid alvo)
    {
        var pilha = new Stack<Guid>([inicio]);
        var visitadas = new HashSet<Guid>();
        while (pilha.Count > 0)
        {
            var atual = pilha.Pop();
            if (atual == alvo) return true;
            if (!visitadas.Add(atual) || !requer.TryGetValue(atual, out var proximas)) continue;
            foreach (var p in proximas) pilha.Push(p);
        }
        return false;
    }
}
