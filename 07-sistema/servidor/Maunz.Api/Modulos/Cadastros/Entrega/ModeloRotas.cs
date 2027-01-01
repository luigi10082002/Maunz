using System.Security.Claims;
using FluentValidation;
using FluentValidation.Results;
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
/// Modelos do catálogo. A leitura é pública (só publicados e opções ativas; o papeleiro vê tudo); a escrita é do papeleiro.
/// Os dados básicos ficam aqui; as partes em <see cref="ModeloEstrutura"/> e as combinações em <see cref="ModeloCombinacoes"/>.
/// </summary>
public sealed class ModeloRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var publico = rotas.MapGroup("/api/v1/modelos").WithTags("Modelos").AllowAnonymous();

        publico.MapGet("/", Listar)
            .WithName("ListarModelos")
            .WithSummary("Catálogo: sem login ou como cliente, só os publicados. O papeleiro vê todos e filtra com ?publicado=true|false (q busca no nome; tamanho até 100).")
            .Produces<ListaPaginada<ModeloResumo>>();

        publico.MapGet("/{id:guid}", Obter)
            .WithName("ObterModelo")
            .WithSummary("O modelo com partes, opções, áreas, combinações, o papel do miolo e as fontes das áreas de texto. Rascunho responde 404, exceto para o papeleiro; opções inativas só aparecem para ele.")
            .Produces<ModeloResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        var gestao = rotas.MapGroup("/api/v1/modelos")
            .WithTags("Modelos")
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        gestao.MapPost("/", Criar)
            .WithName("CriarModelo")
            .WithSummary("Cria o modelo em rascunho (fora do catálogo público), sem partes.")
            .Produces<ModeloResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        gestao.MapPatch("/{id:guid}", Editar)
            .WithName("EditarModelo")
            .WithSummary("Troca medidas, papel, preço, prazo e publicado. Exige a versão atual (If-Match ou campo versao). Publicar com algo faltando devolve 422 listando tudo.")
            .Produces<ModeloResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        gestao.MapDelete("/{id:guid}", Excluir)
            .WithName("ExcluirModelo")
            .WithSummary("Exclusão lógica; repetir também devolve 204.")
            .Produces(StatusCodes.Status204NoContent);

        gestao.MapPut("/{id:guid}/partes", ModeloEstrutura.SubstituirPartes)
            .WithName("SubstituirPartesDoModelo")
            .WithSummary("Troca partes, opções e áreas numa transação. Exige a versão atual (If-Match ou campo versao). Quem vem com id é preservado; opção que sai e já foi usada numa ficha é desativada, não apagada.")
            .Produces<ModeloResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        gestao.MapPut("/{id:guid}/incompatibilidades", ModeloCombinacoes.Substituir)
            .WithName("SubstituirCombinacoesDoModelo")
            .WithSummary("Troca as incompatibilidades e as dependências entre opções do modelo. Exige a versão atual (If-Match ou campo versao). Par repetido, opção de outro modelo e ciclo dão 422.")
            .Produces<ModeloResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static bool EhPapeleiro(ClaimsPrincipal usuario) => usuario.IsInRole(PapelAcesso.Papeleiro.Nome());

    private static async Task<IResult> Listar(ClaimsPrincipal usuario, MaunzDbContext banco, CancellationToken ct, string? q = null, bool? publicado = null, int? pagina = null, int? tamanho = null)
    {
        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        var consulta = banco.Modelos.AsNoTracking();
        if (!EhPapeleiro(usuario)) consulta = consulta.Where(m => m.Publicado);
        else if (publicado is { } filtro) consulta = consulta.Where(m => m.Publicado == filtro);
        if (Normalizacao.TextoOuNulo(q) is { } busca)
        {
            var padrao = Respostas.Contem(busca);
            consulta = consulta.Where(m => EF.Functions.ILike(m.Nome, padrao, "\\"));
        }

        var total = await consulta.CountAsync(ct);
        var itens = await consulta.OrderBy(m => m.Nome).ThenBy(m => m.Id)
            .Skip((numero - 1) * itensPorPagina).Take(itensPorPagina).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<ModeloResumo>(itens.Select(ModeloResumo.De).ToList(), total, numero, itensPorPagina));
    }

    private static async Task<IResult> Obter(Guid id, ClaimsPrincipal usuario, MaunzDbContext banco, CancellationToken ct)
    {
        var papeleiro = EhPapeleiro(usuario);
        var modelo = await banco.Modelos.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id && (papeleiro || m.Publicado), ct);
        return modelo is null ? NaoEncontrado() : Results.Ok(await ModeloEstrutura.CarregarAsync(banco, modelo, !papeleiro, ct));
    }

    private static IResult NaoEncontrado() => Results.Problem(title: "Modelo não encontrado.", statusCode: StatusCodes.Status404NotFound);

    /// <summary>O papel do miolo precisa existir (422 no campo).</summary>
    private static async Task<bool> PapelExisteAsync(MaunzDbContext banco, Guid papelId, ValidationResult validacao, CancellationToken ct)
    {
        if (await banco.Papeis.AnyAsync(p => p.Id == papelId, ct)) return true;
        validacao.Errors.Add(new("papelId", "Papel do miolo não encontrado."));
        return false;
    }

    private static async Task<IResult> Criar(ModeloEntrada corpo, IValidator<ModeloEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        if (validacao.IsValid) await PapelExisteAsync(banco, dados.PapelId!.Value, validacao, ct);
        if (validacao.Errors.Count > 0) return Respostas.Invalido(validacao);

        var modelo = new Modelo(dados.PapelId!.Value, dados.Nome!, dados.Descricao, dados.TipoPeca!, dados.Encadernacao!, dados.Medidas!.Ler(), dados.PrecoBase!.Value, dados.PrazoDiasUteis, null, relogio.GetUtcNow());
        banco.Modelos.Add(modelo);
        await banco.SaveChangesAsync(ct);
        return Results.Created($"/api/v1/modelos/{modelo.Id}", await ModeloEstrutura.CarregarAsync(banco, modelo, false, ct));
    }

    private static async Task<IResult> Editar(Guid id, ModeloEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<ModeloEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? dados.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (validacao.IsValid) await PapelExisteAsync(banco, dados.PapelId!.Value, validacao, ct);
        if (validacao.Errors.Count > 0) return Respostas.Invalido(validacao);

        var modelo = await banco.Modelos.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (modelo is null) return NaoEncontrado();

        banco.Entry(modelo).Property(m => m.Versao).OriginalValue = versao!.Value;
        if (modelo.Versao != versao.Value) return Respostas.VersaoAntiga();

        var publicado = dados.Publicado ?? modelo.Publicado;
        if (publicado && !modelo.Publicado)
        {
            var faltas = ModeloEstrutura.FaltasParaPublicar(await ModeloEstrutura.CarregarAsync(banco, modelo, false, ct));
            if (faltas.Count > 0) return Respostas.Invalido(ModeloEstrutura.Falhas("publicado", faltas));
        }

        modelo.Atualizar(dados.PapelId!.Value, dados.Nome!, dados.Descricao, dados.TipoPeca!, dados.Encadernacao!, dados.Medidas!.Ler(), dados.PrecoBase!.Value, dados.PrazoDiasUteis, publicado, relogio.GetUtcNow());
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        return Results.Ok(await ModeloEstrutura.CarregarAsync(banco, modelo, false, ct));
    }

    private static Task<IResult> Excluir(Guid id, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct) =>
        CadastroComum.ExcluirAsync(banco, banco.Modelos, id, relogio, ct);
}
