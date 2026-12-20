using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>Fornecedores, no molde de <see cref="ClienteRotas"/>. Sem índice único: dois fornecedores podem dividir e-mail ou telefone.</summary>
public sealed class FornecedorRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/fornecedores")
            .WithTags("Fornecedores")
            .RequireAuthorization("papeleiro_ou_estoque")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", Listar)
            .WithName("ListarFornecedores")
            .WithSummary("Lista os fornecedores ativos (q busca em nome, contato, e-mail e telefone; tamanho até 100).")
            .Produces<ListaPaginada<FornecedorResposta>>();

        grupo.MapPost("/", Criar)
            .WithName("CriarFornecedor")
            .WithSummary("Cadastra um fornecedor (só o nome é obrigatório).")
            .Produces<FornecedorResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapGet("/{id:guid}", Obter)
            .WithName("ObterFornecedor")
            .WithSummary("Um fornecedor ativo.")
            .Produces<FornecedorResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapPatch("/{id:guid}", Editar)
            .WithName("EditarFornecedor")
            .WithSummary("Troca os dados do fornecedor. Exige a versão atual (cabeçalho If-Match ou campo versao).")
            .Produces<FornecedorResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapDelete("/{id:guid}", Excluir)
            .WithName("ExcluirFornecedor")
            .WithSummary("Exclusão lógica (o vínculo com os insumos continua legível); repetir também devolve 204.")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static async Task<IResult> Listar(MaunzDbContext banco, CancellationToken ct, string? q = null, int? pagina = null, int? tamanho = null)
    {
        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        var consulta = banco.Fornecedores.AsNoTracking();
        if (Normalizacao.TextoOuNulo(q) is { } busca)
        {
            var padrao = Respostas.Contem(busca);
            consulta = consulta.Where(f => EF.Functions.ILike(f.Nome, padrao, "\\")
                || (f.Contato != null && EF.Functions.ILike(f.Contato, padrao, "\\"))
                || (f.Email != null && EF.Functions.ILike(f.Email, padrao, "\\"))
                || (f.Telefone != null && EF.Functions.ILike(f.Telefone, padrao, "\\")));
        }

        var total = await consulta.CountAsync(ct);
        var itens = await consulta.OrderBy(f => f.Nome).ThenBy(f => f.Id)
            .Skip((numero - 1) * itensPorPagina).Take(itensPorPagina).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<FornecedorResposta>(itens.Select(FornecedorResposta.De).ToList(), total, numero, itensPorPagina));
    }

    private static async Task<IResult> Criar(FornecedorEntrada corpo, IValidator<FornecedorEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var fornecedor = new Fornecedor(dados.Nome!, dados.Contato, dados.Telefone, dados.Email, dados.Observacao, dados.PrazoEntregaDias, dados.CondicaoPagamento, null, relogio.GetUtcNow());
        banco.Fornecedores.Add(fornecedor);
        await banco.SaveChangesAsync(ct);
        return Results.Created($"/api/v1/fornecedores/{fornecedor.Id}", FornecedorResposta.De(fornecedor));
    }

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, CancellationToken ct) =>
        await banco.Fornecedores.AsNoTracking().SingleOrDefaultAsync(f => f.Id == id, ct) is { } fornecedor
            ? Results.Ok(FornecedorResposta.De(fornecedor))
            : Results.Problem(title: "Fornecedor não encontrado.", statusCode: StatusCodes.Status404NotFound);

    private static async Task<IResult> Editar(Guid id, FornecedorEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<FornecedorEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? dados.Versao;
        if (!validacao.IsValid || versao is null)
        {
            if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
            return Respostas.Invalido(validacao);
        }

        var fornecedor = await banco.Fornecedores.SingleOrDefaultAsync(f => f.Id == id, ct);
        if (fornecedor is null) return Results.Problem(title: "Fornecedor não encontrado.", statusCode: StatusCodes.Status404NotFound);

        // O UPDATE leva "WHERE versao = <a que a pessoa viu>": versão antiga não altera nenhuma linha.
        banco.Entry(fornecedor).Property(f => f.Versao).OriginalValue = versao.Value;
        if (fornecedor.Versao != versao.Value) return Respostas.VersaoAntiga();
        fornecedor.Atualizar(dados.Nome!, dados.Contato, dados.Telefone, dados.Email, dados.Observacao, dados.PrazoEntregaDias, dados.CondicaoPagamento, relogio.GetUtcNow());
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        return Results.Ok(FornecedorResposta.De(fornecedor));
    }

    private static Task<IResult> Excluir(Guid id, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct) =>
        CadastroComum.ExcluirAsync(banco, banco.Fornecedores, id, relogio, ct);
}
