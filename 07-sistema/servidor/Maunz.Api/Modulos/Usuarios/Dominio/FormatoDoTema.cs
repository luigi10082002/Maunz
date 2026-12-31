using System.Text.Json;
using System.Text.RegularExpressions;

namespace Maunz.Api.Modulos.Usuarios.Dominio;

/// <summary>
/// O formato do tema (ADR S12-1): só chaves conhecidas, cores #RRGGBB, medidas em px dentro de faixa e fontes embutidas.
/// Nada de CSS livre. Espelha <c>web/src/tema/aplicarTema.ts</c>.
/// </summary>
public static partial class FormatoDoTema
{
    public const int Versao = 1;
    /// <summary>O tema que não troca nada: o site fica com o neutro.</summary>
    public const string Neutro = """{"versao_formato":1}""";

    private static readonly string[] Cores =
    [
        "marca", "marca_forte", "marca_escura", "marca_clara", "marca_suave", "acento", "acento_forte", "acento_claro", "salvia",
        "papel", "creme", "superficie", "tinta", "tinta_suave", "borda", "linha", "sucesso", "aviso", "erro", "info",
    ];
    private static readonly string[] Situacoes =
        ["rascunho", "enviado", "aguardando_sinal", "sinal_pago", "em_producao", "pronto", "entregue", "cancelado"];
    private static readonly string[] Fontes = ["Fraunces", "Nunito"];
    private static readonly Dictionary<string, (int Minimo, int Maximo)> Medidas = new()
    {
        ["raio_campo"] = (0, 32), ["raio_botao"] = (0, 32), ["raio_cartao"] = (0, 48), ["raio_selo"] = (0, 999),
        ["alvo_toque_min"] = (44, 64), ["espaco_base"] = (4, 16),
    };

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex Cor();

    [GeneratedRegex(@"^([0-9]{1,3})px\z")]
    private static partial Regex Pixels();

    /// <summary>Os problemas do tema, por campo; vazio se ele pode ser guardado.</summary>
    public static List<(string Campo, string Mensagem)> Validar(JsonElement tema)
    {
        var erros = new List<(string, string)>();
        Objeto(tema, "tema", erros, (chave, valor, caminho) =>
        {
            switch (chave)
            {
                case "versao_formato":
                    if (valor.ValueKind != JsonValueKind.Number || !valor.TryGetInt32(out var v) || v != Versao)
                        erros.Add((caminho, "A versão do formato é 1."));
                    break;
                case "cores":
                    Objeto(valor, caminho, erros, (nome, cor, onde) => ConferirCor(Cores.Contains(nome), cor, onde, erros));
                    break;
                case "situacoes_do_pedido":
                    Objeto(valor, caminho, erros, (nome, par, onde) =>
                    {
                        if (!Situacoes.Contains(nome)) erros.Add((onde, "Chave desconhecida."));
                        else Objeto(par, onde, erros, (lado, cor, aqui) => ConferirCor(lado is "fundo" or "texto", cor, aqui, erros));
                    });
                    break;
                case "fontes":
                    Objeto(valor, caminho, erros, (nome, fonte, onde) =>
                    {
                        if (nome is not ("titulo" or "texto")) erros.Add((onde, "Chave desconhecida."));
                        else Objeto(fonte, onde, erros, (campo, familia, aqui) =>
                        {
                            if (campo != "familia") erros.Add((aqui, "Chave desconhecida."));
                            else if (familia.ValueKind != JsonValueKind.String || !Fontes.Contains(familia.GetString()))
                                erros.Add((aqui, $"A fonte precisa ser uma destas: {string.Join(", ", Fontes)}."));
                        });
                    });
                    break;
                case "forma":
                    Objeto(valor, caminho, erros, (nome, medida, onde) =>
                    {
                        if (!Medidas.TryGetValue(nome, out var faixa)) { erros.Add((onde, "Chave desconhecida.")); return; }
                        var px = medida.ValueKind == JsonValueKind.String ? Pixels().Match(medida.GetString()!) : Match.Empty;
                        if (!px.Success || int.Parse(px.Groups[1].Value) < faixa.Minimo || int.Parse(px.Groups[1].Value) > faixa.Maximo)
                            erros.Add((onde, $"Use de {faixa.Minimo}px a {faixa.Maximo}px."));
                    });
                    break;
                default:
                    erros.Add((caminho, "Chave desconhecida."));
                    break;
            }
        });
        if (erros.Count == 0 && !tema.TryGetProperty("versao_formato", out _)) erros.Add(("tema.versao_formato", "Informe a versão do formato."));
        return erros;
    }

    private static void ConferirCor(bool conhecida, JsonElement valor, string caminho, List<(string, string)> erros)
    {
        if (!conhecida) erros.Add((caminho, "Chave desconhecida."));
        else if (valor.ValueKind != JsonValueKind.String || !Cor().IsMatch(valor.GetString()!)) erros.Add((caminho, "Use uma cor no formato #RRGGBB."));
    }

    private static void Objeto(JsonElement valor, string caminho, List<(string, string)> erros, Action<string, JsonElement, string> item)
    {
        if (valor.ValueKind != JsonValueKind.Object) { erros.Add((caminho, "Formato inválido.")); return; }
        foreach (var p in valor.EnumerateObject()) item(p.Name, p.Value, $"{caminho}.{p.Name}");
    }
}
