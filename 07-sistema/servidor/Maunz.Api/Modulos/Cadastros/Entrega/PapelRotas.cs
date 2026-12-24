using System.Text.Json;
using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>
/// Papéis do miolo. Não há exclusão: a tabela não tem exclusão lógica e os modelos apontam para o papel.
/// A versão é o <c>xmin</c> da linha.
/// </summary>
public sealed class PapelRotas : IRotas
{
    private const string IndiceNome = "IX_papel_nome";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/papeis")
            .WithTags("Papéis")
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", Listar)
            .WithName("ListarPapeis")
            .WithSummary("Lista os papéis em ordem de nome (q busca no nome; tamanho até 100).")
            .Produces<ListaPaginada<PapelResposta>>();

        grupo.MapPost("/", Criar)
            .WithName("CriarPapel")
            .WithSummary("Cadastra um papel do miolo.")
            .Produces<PapelResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapGet("/{id:guid}", Obter)
            .WithName("ObterPapel")
            .Produces<PapelResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapPatch("/{id:guid}", Editar)
            .WithName("EditarPapel")
            .WithSummary("Troca os dados do papel. Exige a versão atual (cabeçalho If-Match ou campo versao).")
            .Produces<PapelResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static IResult NaoEncontrado() => Results.Problem(title: "Papel não encontrado.", statusCode: StatusCodes.Status404NotFound);

    private static IResult NomeRepetido() => Respostas.Duplicado("nome", "Já existe um papel com este nome.");

    private static async Task<IResult> Listar(MaunzDbContext banco, CancellationToken ct, string? q = null, int? pagina = null, int? tamanho = null)
    {
        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        var consulta = banco.Papeis.AsNoTracking();
        if (Normalizacao.TextoOuNulo(q) is { } busca)
        {
            var padrao = Respostas.Contem(busca);
            consulta = consulta.Where(p => EF.Functions.ILike(p.Nome, padrao, "\\"));
        }

        var total = await consulta.CountAsync(ct);
        var itens = await consulta.OrderBy(p => p.Nome).ThenBy(p => p.Id)
            .Skip((numero - 1) * itensPorPagina).Take(itensPorPagina).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<PapelResposta>(itens.Select(PapelResposta.De).ToList(), total, numero, itensPorPagina));
    }

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, CancellationToken ct) =>
        await banco.Papeis.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct) is { } papel
            ? Results.Ok(PapelResposta.De(papel))
            : NaoEncontrado();

    private static async Task<IResult> Criar(PapelEntrada corpo, IValidator<PapelEntrada> validador, MaunzDbContext banco, UsuarioAtual atual, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var papel = new Papel(Guid.CreateVersion7(), dados.Nome!, (short)dados.Gramatura!.Value, dados.EspessuraFolhaMm!.Value);
        banco.Papeis.Add(papel);
        banco.Add(new Auditoria(atual.Id, "papel", papel.Id, AcaoAuditoria.Criou, null, relogio.GetUtcNow()));
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceNome))
        {
            return NomeRepetido();
        }
        return Results.Created($"/api/v1/papeis/{papel.Id}", PapelResposta.De(papel));
    }

    private static async Task<IResult> Editar(Guid id, PapelEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<PapelEntrada> validador, MaunzDbContext banco, UsuarioAtual atual, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        var versao = uint.TryParse(seNaoMudou?.Trim().Trim('"'), out var v) ? v : dados.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (validacao.Errors.Count > 0) return Respostas.Invalido(validacao);

        var papel = await banco.Papeis.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (papel is null) return NaoEncontrado();
        if (papel.Versao != versao!.Value) return Respostas.VersaoAntiga();

        papel.Atualizar(dados.Nome!, (short)dados.Gramatura!.Value, dados.EspessuraFolhaMm!.Value);
        var mudados = banco.Entry(papel).Properties.Where(p => p.IsModified).Select(p => p.Metadata.GetColumnName()).ToList();
        if (mudados.Count == 0) return Results.Ok(PapelResposta.De(papel));
        banco.Add(new Auditoria(atual.Id, "papel", id, AcaoAuditoria.Alterou, JsonSerializer.Serialize(new { campos = mudados }), relogio.GetUtcNow()));
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceNome))
        {
            return NomeRepetido();
        }
        return Results.Ok(PapelResposta.De(papel));
    }
}
