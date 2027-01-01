using System.Text.Json;
using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Usuarios.Entrega;

/// <summary>Configurações da papelaria: uma linha só, que se lê e se edita. A versão é o <c>xmin</c> da linha.</summary>
public sealed class PapelariaRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        // Pública: o prazo aparece antes de o cliente enviar a foto, e vale antes do login (CA235).
        rotas.MapGet("/api/v1/papelaria/fotos", async (MaunzDbContext banco, CancellationToken ct) =>
                Results.Ok(new GuardaDasFotosResposta(await banco.Papelarias.Select(p => p.DiasRetencaoFoto).SingleAsync(ct))))
            .AllowAnonymous()
            .WithTags("Papelaria")
            .WithName("ObterGuardaDasFotos")
            .WithSummary("Por quantos dias depois da entrega as fotos ficam guardadas; nulo é sem prazo definido.")
            .Produces<GuardaDasFotosResposta>();

        // Pública: a política se lê antes de criar a conta.
        rotas.MapGet("/api/v1/papelaria/privacidade", async (MaunzDbContext banco, CancellationToken ct) =>
                Results.Ok(new PrivacidadeResposta(await banco.Papelarias.Select(p => p.TextoPrivacidade).SingleAsync(ct))))
            .AllowAnonymous()
            .WithTags("Papelaria")
            .WithName("ObterPoliticaDePrivacidade")
            .WithSummary("A política de privacidade da papelaria, texto livre; vazia se não foi publicada.")
            .Produces<PrivacidadeResposta>();

        var grupo = rotas.MapGroup("/api/v1/papelaria")
            .WithTags("Papelaria")
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", async (MaunzDbContext banco, CancellationToken ct) =>
                Results.Ok(PapelariaResposta.De(await banco.Papelarias.AsNoTracking().SingleAsync(ct))))
            .WithName("ObterPapelaria")
            .WithSummary("As configurações da papelaria.")
            .Produces<PapelariaResposta>();

        grupo.MapPatch("/", Editar)
            .WithName("EditarPapelaria")
            .WithSummary("Troca as configurações. Exige a versão atual (cabeçalho If-Match ou campo versao).")
            .Produces<PapelariaResposta>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> Editar(PapelariaEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<PapelariaEntrada> validador, MaunzDbContext banco, UsuarioAtual atual, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        var versao = uint.TryParse(seNaoMudou?.Trim().Trim('"'), out var v) ? v : dados.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var papelaria = await banco.Papelarias.SingleAsync(ct);
        if (papelaria.Versao != versao!.Value) return Respostas.VersaoAntiga();

        papelaria.Atualizar(dados.Nome!, dados.Telefone, dados.PercentualSinal!.Value, (short?)dados.DiasRetencaoFoto,
            (short)dados.AnosRetencaoFinanceiro!.Value, (short)dados.DiasLembreteSinal!.Value, dados.TextoConfirmacao!, dados.Fuso ?? papelaria.Fuso,
            dados.TextoTermos ?? papelaria.TextoTermos, dados.TextoPrivacidade ?? papelaria.TextoPrivacidade);
        var mudados = banco.Entry(papelaria).Properties.Where(p => p.IsModified).Select(p => p.Metadata.GetColumnName()).ToList();
        if (mudados.Count == 0) return Results.Ok(PapelariaResposta.De(papelaria));
        // A papelaria é a única linha e não tem id em uuid: a auditoria usa o id vazio.
        banco.Add(new Auditoria(atual.Id, "papelaria", Guid.Empty, AcaoAuditoria.Alterou, JsonSerializer.Serialize(new { campos = mudados }), relogio.GetUtcNow()));
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        return Results.Ok(PapelariaResposta.De(papelaria));
    }
}
