using System.Globalization;
using System.Text.Json;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Usuarios.Entrega;

public sealed record UsuarioNaListaResposta(Guid Id, string Nome, string Email, string? Telefone, bool Ativo,
    IReadOnlyList<string> Papeis, DateTimeOffset CriadoEm);

public sealed record AuditoriaResposta(Guid Id, Guid? UsuarioId, string Tabela, Guid RegistroId, string Acao,
    JsonElement? Alteracoes, DateTimeOffset CriadoEm);

/// <summary>Consultas do admin: quem entra no sistema e o rastro do que mudou. Só leitura.</summary>
public sealed class AdminRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1")
            .WithTags("Administração")
            .RequireAuthorization("admin")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/usuarios", Usuarios)
            .WithName("ListarUsuarios")
            .WithSummary("Usuários por nome (tamanho até 100).")
            .Produces<ListaPaginada<UsuarioNaListaResposta>>();

        grupo.MapGet("/auditoria", Auditoria)
            .WithName("ListarAuditoria")
            .WithSummary("Rastro das mudanças, o mais novo primeiro (tabela, registroId, usuarioId, acao, de e ate opcionais; tamanho até 100).")
            .Produces<ListaPaginada<AuditoriaResposta>>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> Usuarios(MaunzDbContext banco, CancellationToken ct, int? pagina = null, int? tamanho = null)
    {
        var (numero, porPagina) = Respostas.Limites(pagina, tamanho);
        var consulta = banco.Usuarios.AsNoTracking();
        var total = await consulta.CountAsync(ct);
        var linhas = await consulta.OrderBy(u => u.Nome).ThenBy(u => u.Id).Skip((numero - 1) * porPagina).Take(porPagina)
            .Include(u => u.Papeis).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<UsuarioNaListaResposta>(
            [.. linhas.Select(u => new UsuarioNaListaResposta(u.Id, u.Nome, u.Email, u.Telefone, u.Ativo,
                [.. u.Papeis.Select(p => p.Papel).Order().Select(p => p.Nome())], u.CriadoEm))],
            total, numero, porPagina));
    }

    // Os filtros chegam como texto para o valor mal escrito virar 422 com o campo, e não 400.
    private static async Task<IResult> Auditoria(MaunzDbContext banco, CancellationToken ct, string? tabela = null, string? registroId = null,
        string? usuarioId = null, string? acao = null, string? de = null, string? ate = null, int? pagina = null, int? tamanho = null)
    {
        var consulta = banco.Auditorias.AsNoTracking();
        if (Normalizacao.TextoOuNulo(tabela) is { } nome)
        {
            if (banco.Model.GetEntityTypes().All(t => t.GetTableName() != nome)) return PedidoFluxoRotas.Campo("tabela", "Tabela desconhecida.");
            consulta = consulta.Where(a => a.Tabela == nome);
        }
        if (Normalizacao.TextoOuNulo(registroId) is { } texto)
        {
            if (!Guid.TryParse(texto, out var id)) return PedidoFluxoRotas.Campo("registroId", "Id inválido.");
            consulta = consulta.Where(a => a.RegistroId == id);
        }
        if (Normalizacao.TextoOuNulo(usuarioId) is { } quem)
        {
            if (!Guid.TryParse(quem, out var id)) return PedidoFluxoRotas.Campo("usuarioId", "Id inválido.");
            consulta = consulta.Where(a => a.UsuarioId == id);
        }
        if (Normalizacao.TextoOuNulo(acao) is { } feita)
        {
            if (Enum.GetValues<AcaoAuditoria>().Where(a => PedidoRotas.Texto(a) == feita).ToList() is not [var qual])
                return PedidoFluxoRotas.Campo("acao", "A ação é criou, alterou ou excluiu.");
            consulta = consulta.Where(a => a.Acao == qual);
        }
        // Só a data é o dia da papelaria (RNF11).
        var zona = TimeZoneInfo.FindSystemTimeZoneById(await banco.Papelarias.Select(p => p.Fuso).SingleAsync(ct));
        if (!LerData(de, zona, fimDoDia: false, out var inicio)) return PedidoFluxoRotas.Campo("de", "Data inválida (ISO 8601).");
        if (!LerData(ate, zona, fimDoDia: true, out var fim)) return PedidoFluxoRotas.Campo("ate", "Data inválida (ISO 8601).");
        if (inicio > fim) return PedidoFluxoRotas.Campo("ate", "O fim é antes do começo.");
        if (inicio is { } desde) consulta = consulta.Where(a => a.CriadoEm >= desde);
        if (fim is { } ateQuando) consulta = consulta.Where(a => a.CriadoEm <= ateQuando);

        var (numero, porPagina) = Respostas.Limites(pagina, tamanho);
        var total = await consulta.CountAsync(ct);
        var linhas = await consulta.OrderByDescending(a => a.CriadoEm).ThenByDescending(a => a.Id)
            .Skip((numero - 1) * porPagina).Take(porPagina).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<AuditoriaResposta>(
            [.. linhas.Select(a => new AuditoriaResposta(a.Id, a.UsuarioId, a.Tabela, a.RegistroId, PedidoRotas.Texto(a.Acao),
                a.Alteracoes is null ? null : JsonSerializer.Deserialize<JsonElement>(a.Alteracoes), a.CriadoEm))],
            total, numero, porPagina));
    }

    /// <summary>Data e hora ISO 8601 (sem fuso, UTC). Só a data vale o dia no fuso da papelaria: inteiro, em <c>ate</c>.</summary>
    internal static bool LerData(string? texto, TimeZoneInfo zona, bool fimDoDia, out DateTimeOffset? data)
    {
        data = null;
        if (Normalizacao.TextoOuNulo(texto) is not { } valor) return true;
        if (DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var dia))
        {
            if (dia.Year is < 1900 or > 9000) return false; // nas pontas do calendário a conta estoura
            var meiaNoite = (fimDoDia ? dia.AddDays(1) : dia).ToDateTime(TimeOnly.MinValue);
            // GetUtcOffset não falha na meia-noite que o horário de verão pulou.
            var comeco = new DateTimeOffset(meiaNoite, zona.GetUtcOffset(meiaNoite)).ToUniversalTime();
            data = fimDoDia ? comeco.AddMicroseconds(-1) : comeco;
            return true;
        }
        if (!DateTimeOffset.TryParse(valor, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var lida)) return false;
        data = lida.ToUniversalTime();
        return true;
    }
}
