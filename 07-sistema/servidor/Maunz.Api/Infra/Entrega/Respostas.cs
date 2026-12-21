using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Maunz.Api.Infra.Entrega;

/// <summary>Resposta de toda lista paginada.</summary>
public sealed record ListaPaginada<T>(IReadOnlyList<T> Itens, int Total, int Pagina, int Tamanho);

/// <summary>Os erros no formato Problem Details que todos os cadastros devolvem.</summary>
public static class Respostas
{
    public const int TamanhoPadrao = 20;
    public const int TamanhoMaximo = 100;

    /// <summary>422 com <c>errors</c> por campo (em camelCase).</summary>
    public static IResult Invalido(FluentValidation.Results.ValidationResult resultado) =>
        Results.ValidationProblem(
            resultado.Errors.GroupBy(e => Camel(e.PropertyName)).ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()),
            title: "Há campos inválidos.", statusCode: StatusCodes.Status422UnprocessableEntity);

    /// <summary>409 apontando o campo repetido.</summary>
    public static IResult Duplicado(string campo, string mensagem) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { [campo] = [mensagem] },
            title: "Já existe um cadastro com este valor.", statusCode: StatusCodes.Status409Conflict);

    /// <summary>409 de quem salvou com uma versão que já mudou.</summary>
    public static IResult VersaoAntiga() =>
        Results.Problem(title: "O cadastro mudou desde que você o abriu.", detail: "Recarregue e tente de novo.", statusCode: StatusCodes.Status409Conflict);

    /// <summary>Violação de índice único do PostgreSQL (23505) com o nome do índice dado.</summary>
    public static bool ViolouIndice(DbUpdateException erro, string indice) =>
        erro.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } pg && pg.ConstraintName == indice;

    /// <summary>Página de 1 até este valor: mais que isso estouraria o deslocamento (inteiro) e a lista já viria vazia.</summary>
    public const int PaginaMaxima = 1_000_000;

    /// <summary>Limites da paginação: página de 1 a <see cref="PaginaMaxima"/>, tamanho de 1 a 100.</summary>
    public static (int Pagina, int Tamanho) Limites(int? pagina, int? tamanho) =>
        (Math.Clamp(pagina ?? 1, 1, PaginaMaxima), Math.Clamp(tamanho ?? TamanhoPadrao, 1, TamanhoMaximo));

    /// <summary>Texto para o <c>ILIKE</c> sem tratar % e _ digitados como curinga.</summary>
    public static string Contem(string texto) =>
        "%" + texto.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";

    /// <summary>camelCase em cada trecho do caminho ("Partes[0].Opcoes[1].Nome" vira "partes[0].opcoes[1].nome").</summary>
    private static string Camel(string nome) => System.Text.RegularExpressions.Regex.Replace(nome, @"(^|\.)([A-Z])", m => m.Groups[1].Value + char.ToLowerInvariant(m.Groups[2].Value[0]));
}

public static class Normalizacao
{
    /// <summary>Texto vazio ou só com espaços vira nulo; o resto perde os espaços das pontas.</summary>
    public static string? TextoOuNulo(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    /// <summary>Só os dígitos; sem nenhum, nulo.</summary>
    public static string? SomenteDigitos(string? texto)
    {
        var digitos = texto is null ? "" : new string(texto.Where(char.IsAsciiDigit).ToArray());
        return digitos.Length == 0 ? null : digitos;
    }
}
