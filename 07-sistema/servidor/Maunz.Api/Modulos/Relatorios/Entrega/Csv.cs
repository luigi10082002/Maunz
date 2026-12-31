using System.Globalization;
using System.Text;

namespace Maunz.Api.Modulos.Relatorios.Entrega;

/// <summary>Os relatórios em CSV para a planilha em português (CA143): UTF-8 com BOM, <c>;</c> e vírgula decimal.</summary>
internal static class Csv
{
    private static readonly CultureInfo Portugues = CultureInfo.GetCultureInfo("pt-BR");

    public static IResult Arquivo(string relatorio, DateOnly de, DateOnly ate, string[] cabecalho, IEnumerable<object?[]> linhas)
    {
        var texto = new StringBuilder();
        foreach (var linha in linhas.Prepend(cabecalho))
            texto.AppendJoin(';', linha.Select(Celula)).Append("\r\n");
        return Results.File([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(texto.ToString())], "text/csv; charset=utf-8",
            $"{relatorio}_{de:yyyy-MM-dd}_{ate:yyyy-MM-dd}.csv");
    }

    private static string Celula(object? valor) => valor switch
    {
        null => "",
        string texto => Texto(texto),
        decimal numero => numero.ToString("0.00#", Portugues),
        DateOnly dia => dia.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
        bool sim => sim ? "Sim" : "Não",
        _ => Convert.ToString(valor, CultureInfo.InvariantCulture)!,
    };

    /// <summary>A planilha executa o que começa como fórmula: o apóstrofo deixa como texto. Só texto, para o número negativo seguir número.</summary>
    private static string Texto(string texto)
    {
        if (texto.Length > 0 && texto[0] is '=' or '+' or '-' or '@' or '\t' or '\r') texto = "'" + texto;
        return texto.AsSpan().IndexOfAny(";\"\r\n") < 0 ? texto : $"\"{texto.Replace("\"", "\"\"")}\"";
    }
}
