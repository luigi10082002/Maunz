using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Pagar.Entrega;

public sealed class CategoriaDespesaRotas : IRotas
{
    private const string IndiceDoNome = "categoria_despesa_nome_unico";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/categorias-despesa")
            .WithTags("Contas a pagar")
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", async (MaunzDbContext banco, CancellationToken ct) =>
                Results.Ok((await banco.CategoriasDespesa.AsNoTracking().OrderBy(c => c.Nome).ThenBy(c => c.Id).ToListAsync(ct))
                    .Select(CategoriaDespesaResposta.De)))
            .WithName("ListarCategoriasDeDespesa")
            .WithSummary("As categorias de despesa, ativas ou não.")
            .Produces<IReadOnlyList<CategoriaDespesaResposta>>();

        grupo.MapPost("/", Criar)
            .WithName("CriarCategoriaDeDespesa")
            .WithSummary("Cadastra uma categoria; o nome não se repete entre as ativas.")
            .Produces<CategoriaDespesaResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapPatch("/{id:guid}", Editar)
            .WithName("EditarCategoriaDeDespesa")
            .WithSummary("Renomeia, ativa ou desativa a categoria.")
            .Produces<CategoriaDespesaResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> Criar(CategoriaDespesaEntrada corpo, IValidator<CategoriaDespesaEntrada> validador,
        MaunzDbContext banco, UsuarioAtual atual, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var categoria = new CategoriaDespesa(corpo.Nome!.Trim());
        banco.Add(categoria);
        banco.Add(new Auditoria(atual.Id, "categoria_despesa", categoria.Id, AcaoAuditoria.Criou, null, relogio.GetUtcNow()));
        return await SalvarAsync(banco, ct)
            ?? Results.Created($"/api/v1/categorias-despesa/{categoria.Id}", CategoriaDespesaResposta.De(categoria));
    }

    private static async Task<IResult> Editar(Guid id, CategoriaDespesaEntrada corpo, IValidator<CategoriaDespesaEntrada> validador,
        MaunzDbContext banco, UsuarioAtual atual, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        if (corpo.Ativo is null) validacao.Errors.Add(new("ativo", "Informe se a categoria está ativa."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var categoria = await banco.CategoriasDespesa.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (categoria is null) return Results.Problem(title: "Categoria não encontrada.", statusCode: StatusCodes.Status404NotFound);

        categoria.Atualizar(corpo.Nome!.Trim(), corpo.Ativo!.Value);
        if (banco.Entry(categoria).Properties.Any(p => p.IsModified))
            banco.Add(new Auditoria(atual.Id, "categoria_despesa", categoria.Id, AcaoAuditoria.Alterou, null, relogio.GetUtcNow()));
        return await SalvarAsync(banco, ct) ?? Results.Ok(CategoriaDespesaResposta.De(categoria));
    }

    /// <summary>Nulo quando gravou; 409 quando o nome já é de outra categoria ativa.</summary>
    private static async Task<IResult?> SalvarAsync(MaunzDbContext banco, CancellationToken ct)
    {
        try
        {
            await banco.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceDoNome))
        {
            return Respostas.Duplicado("nome", "Já há uma categoria ativa com este nome.");
        }
    }
}
