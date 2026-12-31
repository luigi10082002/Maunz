using System.Text.Json;
using FluentValidation.Results;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Usuarios.Aplicacao;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Usuarios.Entrega;

/// <summary><c>Logotipo</c> é o caminho da rota que o serve, ou nulo; muda a cada troca, para o cache não segurar o antigo.</summary>
public sealed record TemaResposta(JsonElement Tema, string Nome, string? Logotipo, uint Versao)
{
    public static TemaResposta De(Papelaria p)
    {
        using var tema = JsonDocument.Parse(p.Tema ?? FormatoDoTema.Neutro);
        return new(tema.RootElement.Clone(), p.Nome,
            p.LogoChave is { } chave ? $"/api/v1/tema/logo?v={Path.GetFileNameWithoutExtension(chave)}" : null, p.Versao);
    }
}

/// <summary>Aparência do site (ADR S12-1): leitura pública, porque vale antes do login; só o papeleiro troca.</summary>
public sealed class TemaRotas : IRotas
{
    private const int TemaMaximo = 16 * 1024;

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/tema").WithTags("Tema");

        grupo.MapGet("/", async (MaunzDbContext banco, CancellationToken ct) =>
                Results.Ok(TemaResposta.De(await banco.Papelarias.AsNoTracking().SingleAsync(ct))))
            .AllowAnonymous()
            .WithName("ObterTema")
            .WithSummary("O tema do site; sem um salvo, o neutro.")
            .Produces<TemaResposta>();

        grupo.MapGet("/logo", Logo)
            .AllowAnonymous()
            .WithName("ObterLogotipo")
            .WithSummary("O logotipo da papelaria, em PNG.")
            .Produces(StatusCodes.Status200OK, contentType: "image/png")
            .ProducesProblem(StatusCodes.Status404NotFound);

        var doPapeleiro = grupo.MapGroup("")
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        doPapeleiro.MapPut("/", Salvar)
            .WithName("SalvarTema")
            .WithSummary("Troca o tema (multipart: tema em JSON, logotipo opcional e versao, ou If-Match). Sem logotipo, fica o atual.")
            .DisableAntiforgery() // a autenticação é por token, sem cookie
            .WithMetadata(new RequestSizeLimitAttribute(Logotipo.TamanhoMaximo + 64 * 1024))
            .Produces<TemaResposta>();

        doPapeleiro.MapDelete("/", Restaurar)
            .WithName("RestaurarTema")
            .WithSummary("Volta ao neutro e apaga o logotipo. Exige a versão atual (If-Match ou ?versao=).")
            .Produces<TemaResposta>();
    }

    private static async Task<IResult> Logo(HttpContext http, MaunzDbContext banco, Armazenamento armazenamento, CancellationToken ct)
    {
        var chave = await banco.Papelarias.AsNoTracking().Select(p => p.LogoChave).SingleAsync(ct);
        var objeto = chave is null ? null : await armazenamento.AbrirAsync(chave, ct);
        if (objeto is null) return Results.Problem(title: "Não há logotipo.", statusCode: StatusCodes.Status404NotFound);
        http.Response.RegisterForDispose(objeto);
        http.Response.Headers.CacheControl = "public, max-age=86400";
        return Results.Stream(objeto.ResponseStream, "image/png");
    }

    private static async Task<IResult> Salvar([FromForm] string? tema, IFormFile? logotipo, [FromForm] string? versao,
        [FromHeader(Name = "If-Match")] string? seNaoMudou, MaunzDbContext banco, Armazenamento armazenamento,
        UsuarioAtual atual, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        void Erro(string campo, string mensagem) => validacao.Errors.Add(new(campo, mensagem));

        var lida = Versao(seNaoMudou ?? versao);
        if (lida is null) Erro("versao", "Informe a versão atual (If-Match ou campo versao).");

        string? json = null;
        if (string.IsNullOrWhiteSpace(tema) || tema.Length > TemaMaximo) Erro("tema", "Envie o tema em JSON, com até 16 mil letras.");
        else
        {
            try
            {
                using var documento = JsonDocument.Parse(tema);
                foreach (var (campo, mensagem) in FormatoDoTema.Validar(documento.RootElement)) Erro(campo, mensagem);
                json = JsonSerializer.Serialize(documento.RootElement);
            }
            catch (JsonException)
            {
                Erro("tema", "O tema não é um JSON válido.");
            }
        }

        byte[]? png = null;
        if (logotipo is not null)
        {
            if (logotipo.Length > Logotipo.TamanhoMaximo) Erro("logotipo", "O logotipo passa de 2 MB.");
            else
            {
                using var original = new MemoryStream();
                await logotipo.CopyToAsync(original, ct);
                (png, var falha) = Logotipo.Regravar(original.ToArray());
                if (falha is not null) Erro("logotipo", falha);
            }
        }
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var papelaria = await banco.Papelarias.SingleAsync(ct);
        if (papelaria.Versao != lida!.Value) return Respostas.VersaoAntiga();

        var antiga = papelaria.LogoChave;
        var nova = png is null ? antiga : $"tema/logo-{Guid.NewGuid():N}.png";
        if (png is not null) await armazenamento.GuardarAsync(nova!, png, "image/png", ct);
        papelaria.TrocarTema(json, nova);
        var salvo = await GravarAsync(banco, papelaria, atual, relogio, ct);
        if (png is not null)
        {
            var sobra = salvo ? antiga : nova;
            if (sobra is not null) await armazenamento.ApagarAsync(sobra, ct);
        }
        return salvo ? Results.Ok(TemaResposta.De(papelaria)) : Respostas.VersaoAntiga();
    }

    private static async Task<IResult> Restaurar(uint? versao, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, Armazenamento armazenamento, UsuarioAtual atual, TimeProvider relogio, CancellationToken ct)
    {
        var lida = Versao(seNaoMudou) ?? versao;
        if (lida is null)
            return Respostas.Invalido(new ValidationResult([new ValidationFailure("versao", "Informe a versão atual (If-Match ou ?versao=).")]));
        var papelaria = await banco.Papelarias.SingleAsync(ct);
        if (papelaria.Versao != lida.Value) return Respostas.VersaoAntiga();

        var antiga = papelaria.LogoChave;
        papelaria.TrocarTema(null, null);
        if (!await GravarAsync(banco, papelaria, atual, relogio, ct)) return Respostas.VersaoAntiga();
        if (antiga is not null) await armazenamento.ApagarAsync(antiga, ct);
        return Results.Ok(TemaResposta.De(papelaria));
    }

    private static uint? Versao(string? texto) => uint.TryParse(texto?.Trim().Trim('"'), out var v) ? v : null;

    /// <summary>Grava com a auditoria; falso se outra pessoa salvou no meio do caminho.</summary>
    private static async Task<bool> GravarAsync(MaunzDbContext banco, Papelaria papelaria, UsuarioAtual atual, TimeProvider relogio, CancellationToken ct)
    {
        var mudados = banco.Entry(papelaria).Properties.Where(p => p.IsModified).Select(p => p.Metadata.GetColumnName()).ToList();
        if (mudados.Count == 0) return true;
        // Como nas configurações: a papelaria não tem id em uuid.
        banco.Add(new Auditoria(atual.Id, "papelaria", Guid.Empty, AcaoAuditoria.Alterou, JsonSerializer.Serialize(new { campos = mudados }), relogio.GetUtcNow()));
        try
        {
            await banco.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }
}
