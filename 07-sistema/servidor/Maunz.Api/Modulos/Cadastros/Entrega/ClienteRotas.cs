using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>
/// Molde dos cadastros: grupo com papel, lista paginada com busca, normalizar e validar antes de gravar (422),
/// versão para editar (409), exclusão lógica idempotente e erro de duplicidade traduzido do índice único (409).
/// </summary>
public sealed class ClienteRotas : IRotas
{
    private const string IndiceEmail = "cliente_email_unico";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/clientes")
            .WithTags("Clientes")
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", Listar)
            .WithName("ListarClientes")
            .WithSummary("Lista os clientes ativos (q busca em nome, e-mail e telefone; tamanho até 100).")
            .Produces<ListaPaginada<ClienteResposta>>();

        grupo.MapPost("/", Criar)
            .WithName("CriarCliente")
            .WithSummary("Cadastra um cliente (nome e telefone ou e-mail).")
            .Produces<ClienteResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesValidationProblem(StatusCodes.Status409Conflict);

        grupo.MapGet("/{id:guid}", Obter)
            .WithName("ObterCliente")
            .WithSummary("Um cliente ativo.")
            .Produces<ClienteResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapPatch("/{id:guid}", Editar)
            .WithName("EditarCliente")
            .WithSummary("Troca os dados do cliente. Exige a versão atual (cabeçalho If-Match ou campo versao).")
            .Produces<ClienteResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapDelete("/{id:guid}", Excluir)
            .WithName("ExcluirCliente")
            .WithSummary("Exclusão lógica; repetir também devolve 204.")
            .Produces(StatusCodes.Status204NoContent);
    }

    private static async Task<IResult> Listar(MaunzDbContext banco, CancellationToken ct, string? q = null, int? pagina = null, int? tamanho = null)
    {
        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        var consulta = banco.Clientes.AsNoTracking();
        if (Normalizacao.TextoOuNulo(q) is { } busca)
        {
            var padrao = Respostas.Contem(busca);
            consulta = consulta.Where(c => EF.Functions.ILike(c.Nome, padrao, "\\")
                || (c.Email != null && EF.Functions.ILike(c.Email, padrao, "\\"))
                || (c.Telefone != null && EF.Functions.ILike(c.Telefone, padrao, "\\")));
        }

        var total = await consulta.CountAsync(ct);
        var itens = await consulta.OrderBy(c => c.Nome).ThenBy(c => c.Id)
            .Skip((numero - 1) * itensPorPagina).Take(itensPorPagina).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<ClienteResposta>(itens.Select(ClienteResposta.De).ToList(), total, numero, itensPorPagina));
    }

    private static async Task<IResult> Criar(ClienteEntrada corpo, IValidator<ClienteEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var cliente = new Cliente(dados.Nome!, dados.Email, dados.Telefone, dados.Cpf, dados.Observacao, null, relogio.GetUtcNow());
        banco.Clientes.Add(cliente);
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceEmail))
        {
            return Respostas.Duplicado("email", "Já existe um cliente com este e-mail.");
        }
        return Results.Created($"/api/v1/clientes/{cliente.Id}", ClienteResposta.De(cliente));
    }

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, CancellationToken ct) =>
        await banco.Clientes.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct) is { } cliente
            ? Results.Ok(ClienteResposta.De(cliente))
            : Results.Problem(title: "Cliente não encontrado.", statusCode: StatusCodes.Status404NotFound);

    private static async Task<IResult> Editar(Guid id, ClienteEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<ClienteEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        var versao = LerVersao(seNaoMudou) ?? dados.Versao;
        if (!validacao.IsValid || versao is null)
        {
            if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
            return Respostas.Invalido(validacao);
        }

        var cliente = await banco.Clientes.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (cliente is null) return Results.Problem(title: "Cliente não encontrado.", statusCode: StatusCodes.Status404NotFound);

        // O UPDATE leva "WHERE versao = <a que a pessoa viu>": versão antiga não altera nenhuma linha.
        banco.Entry(cliente).Property(c => c.Versao).OriginalValue = versao.Value;
        if (cliente.Versao != versao.Value) return Respostas.VersaoAntiga();
        cliente.Atualizar(dados.Nome!, dados.Email, dados.Telefone, dados.Cpf, dados.Observacao, relogio.GetUtcNow());
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceEmail))
        {
            return Respostas.Duplicado("email", "Já existe um cliente com este e-mail.");
        }
        return Results.Ok(ClienteResposta.De(cliente));
    }

    private static async Task<IResult> Excluir(Guid id, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        // Duas tentativas: se alguém editou no meio, recarrega e exclui a versão nova.
        for (var tentativa = 0; ; tentativa++)
        {
            var cliente = await banco.Clientes.SingleOrDefaultAsync(c => c.Id == id, ct);
            if (cliente is null) return Results.NoContent(); // já excluído (ou nunca existiu): repetir é seguro
            cliente.Excluir(null, relogio.GetUtcNow());
            try
            {
                await banco.SaveChangesAsync(ct);
                return Results.NoContent();
            }
            catch (DbUpdateConcurrencyException) when (tentativa == 0)
            {
                banco.ChangeTracker.Clear();
            }
        }
    }

    /// <summary>If-Match com a versão, com ou sem aspas ("3").</summary>
    private static int? LerVersao(string? cabecalho) =>
        int.TryParse(cabecalho?.Trim().Trim('"'), out var v) ? v : null;
}
