using System.Globalization;
using Maunz.Api.Modulos.Pedidos.Entrega;

namespace Maunz.Api.Modulos.Relatorios.Entrega;

/// <summary>O período e o formato pedidos a um relatório (RN161): os mesmos para todos.</summary>
internal static class Periodo
{
    public const int MaximoDeDias = 366;

    /// <summary>A resposta 422 do primeiro campo errado; nulo quando dá para seguir.</summary>
    public static IResult? Ler(string? de, string? ate, string? formato, out DateOnly primeiro, out DateOnly ultimo)
    {
        (primeiro, ultimo) = (default, default);
        if (LerDia(de) is not { } inicio) return PedidoFluxoRotas.Campo("de", "Informe a data como AAAA-MM-DD.");
        if (LerDia(ate) is not { } fim) return PedidoFluxoRotas.Campo("ate", "Informe a data como AAAA-MM-DD.");
        if (fim < inicio) return PedidoFluxoRotas.Campo("ate", "O fim é antes do começo.");
        if (fim.DayNumber - inicio.DayNumber >= MaximoDeDias) return PedidoFluxoRotas.Campo("ate", $"O período passa de {MaximoDeDias} dias.");
        if (formato is not (null or "json" or "csv")) return PedidoFluxoRotas.Campo("formato", "Use json ou csv.");
        (primeiro, ultimo) = (inicio, fim);
        return null;
    }

    private static DateOnly? LerDia(string? texto) =>
        DateOnly.TryParseExact(texto?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia)
            && dia.Year is >= 1900 and <= 9000 ? dia : null;
}
