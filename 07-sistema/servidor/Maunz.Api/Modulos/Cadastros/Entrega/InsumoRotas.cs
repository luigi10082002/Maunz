using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>Insumos e a lista de fornecedores de cada um, no molde de <see cref="FornecedorRotas"/>.</summary>
public sealed class InsumoRotas : IRotas
{
    private const string IndiceNome = "insumo_nome_unico";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/insumos")
            .WithTags("Insumos")
            .RequireAuthorization("papeleiro_ou_estoque")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", Listar)
            .WithName("ListarInsumos")
            .WithSummary("Lista os insumos ativos com os fornecedores de cada um (q busca no nome; tamanho até 100).")
            .Produces<ListaPaginada<InsumoResposta>>();

        grupo.MapPost("/", Criar)
            .WithName("CriarInsumo")
            .WithSummary("Cadastra um insumo (nome e unidade são obrigatórios; custo e estoque mínimo começam em 0).")
            .Produces<InsumoResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapGet("/{id:guid}", Obter)
            .WithName("ObterInsumo")
            .WithSummary("Um insumo ativo, com a lista de fornecedores.")
            .Produces<InsumoResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapPatch("/{id:guid}", Editar)
            .WithName("EditarInsumo")
            .WithSummary("Troca os dados do insumo. Exige a versão atual (cabeçalho If-Match ou campo versao).")
            .Produces<InsumoResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapDelete("/{id:guid}", Excluir)
            .WithName("ExcluirInsumo")
            .WithSummary("Exclusão lógica; repetir também devolve 204.")
            .Produces(StatusCodes.Status204NoContent);

        grupo.MapPut("/{id:guid}/fornecedores", SubstituirFornecedores)
            .WithName("SubstituirFornecedoresDoInsumo")
            .WithSummary("Troca a lista inteira de fornecedores do insumo. Exige a versão atual (If-Match ou campo versao). Vazia remove todos; no máximo um principal; repetir é seguro.")
            .Produces<InsumoResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    /// <summary>Fornecedores dos insumos dados, com o nome (mesmo de fornecedor já excluído: o vínculo continua legível).</summary>
    private static async Task<ILookup<Guid, InsumoFornecedorResposta>> CarregarFornecedores(MaunzDbContext banco, IReadOnlyCollection<Guid> insumos, CancellationToken ct)
    {
        var linhas = await (from v in banco.InsumoFornecedores.AsNoTracking()
                            join f in banco.Fornecedores.IgnoreQueryFilters().AsNoTracking() on v.FornecedorId equals f.Id
                            where insumos.Contains(v.InsumoId)
                            orderby f.Nome, f.Id
                            select new { v.InsumoId, Resposta = new InsumoFornecedorResposta(v.FornecedorId, f.Nome, v.CodigoFornecedor, v.UltimoCusto, v.Preferido, v.QuantidadePorEmbalagem) })
            .ToListAsync(ct);
        return linhas.ToLookup(l => l.InsumoId, l => l.Resposta);
    }

    private static async Task<InsumoResposta> Montar(MaunzDbContext banco, Insumo insumo, CancellationToken ct) =>
        InsumoResposta.De(insumo, (await CarregarFornecedores(banco, [insumo.Id], ct))[insumo.Id].ToList());

    private static async Task<IResult> Listar(MaunzDbContext banco, CancellationToken ct, string? q = null, int? pagina = null, int? tamanho = null)
    {
        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        var consulta = banco.Insumos.AsNoTracking();
        if (Normalizacao.TextoOuNulo(q) is { } busca)
        {
            var padrao = Respostas.Contem(busca);
            consulta = consulta.Where(i => EF.Functions.ILike(i.Nome, padrao, "\\"));
        }

        var total = await consulta.CountAsync(ct);
        var itens = await consulta.OrderBy(i => i.Nome).ThenBy(i => i.Id)
            .Skip((numero - 1) * itensPorPagina).Take(itensPorPagina).ToListAsync(ct);
        var fornecedores = await CarregarFornecedores(banco, itens.Select(i => i.Id).ToList(), ct);
        return Results.Ok(new ListaPaginada<InsumoResposta>(itens.Select(i => InsumoResposta.De(i, fornecedores[i.Id].ToList())).ToList(), total, numero, itensPorPagina));
    }

    private static async Task<IResult> Criar(InsumoEntrada corpo, IValidator<InsumoEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var insumo = new Insumo(dados.Nome!, dados.LerUnidadeValida(), dados.CustoUnitario ?? 0m, dados.EstoqueMinimo ?? 0m, null, relogio.GetUtcNow());
        banco.Insumos.Add(insumo);
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceNome))
        {
            return Respostas.Duplicado("nome", "Já existe um insumo com este nome.");
        }
        return Results.Created($"/api/v1/insumos/{insumo.Id}", InsumoResposta.De(insumo, []));
    }

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, CancellationToken ct) =>
        await banco.Insumos.AsNoTracking().SingleOrDefaultAsync(i => i.Id == id, ct) is { } insumo
            ? Results.Ok(await Montar(banco, insumo, ct))
            : NaoEncontrado();

    private static IResult NaoEncontrado() => Results.Problem(title: "Insumo não encontrado.", statusCode: StatusCodes.Status404NotFound);

    private static async Task<IResult> Editar(Guid id, InsumoEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<InsumoEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? dados.Versao;
        if (!validacao.IsValid || versao is null)
        {
            if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
            return Respostas.Invalido(validacao);
        }

        var insumo = await banco.Insumos.SingleOrDefaultAsync(i => i.Id == id, ct);
        if (insumo is null) return NaoEncontrado();

        banco.Entry(insumo).Property(i => i.Versao).OriginalValue = versao.Value;
        if (insumo.Versao != versao.Value) return Respostas.VersaoAntiga();
        var unidade = dados.LerUnidadeValida();
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (insumo.Unidade != unidade)
        {
            // RN124: o que já foi comprado está na unidade antiga. A trava segura uma compra que esteja sendo gravada.
            await banco.Database.ExecuteSqlAsync($"SELECT 1 FROM insumo WHERE id = {id} FOR UPDATE", ct);
            if (await banco.CompraItens.AnyAsync(i => i.InsumoId == id, ct) || await banco.MovimentosEstoque.AnyAsync(m => m.InsumoId == id, ct))
            {
                validacao.Errors.Add(new("unidade", "O insumo já tem compra ou estoque: a unidade não muda."));
                return Respostas.Invalido(validacao);
            }
        }
        insumo.Atualizar(dados.Nome!, unidade, dados.CustoUnitario ?? 0m, dados.EstoqueMinimo ?? 0m, relogio.GetUtcNow());
        try
        {
            await banco.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceNome))
        {
            return Respostas.Duplicado("nome", "Já existe um insumo com este nome.");
        }
        return Results.Ok(await Montar(banco, insumo, ct));
    }

    private static Task<IResult> Excluir(Guid id, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct) =>
        CadastroComum.ExcluirAsync(banco, banco.Insumos, id, relogio, ct);

    private static async Task<IResult> SubstituirFornecedores(Guid id, InsumoFornecedoresEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou, IValidator<InsumoFornecedoresEntrada> validador,
        MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? dados.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var insumo = await banco.Insumos.SingleOrDefaultAsync(i => i.Id == id, ct);
        if (insumo is null) return NaoEncontrado();

        banco.Entry(insumo).Property(i => i.Versao).OriginalValue = versao!.Value;
        if (insumo.Versao != versao.Value) return Respostas.VersaoAntiga();

        // Fornecedor inexistente ou excluído (o filtro de exclusão lógica já o esconde) não entra na lista.
        var pedidos = dados.Fornecedores!;
        var ids = pedidos.Select(f => f.FornecedorId!.Value).ToList();
        var existentes = await banco.Fornecedores.Where(f => ids.Contains(f.Id)).Select(f => f.Id).ToListAsync(ct);
        for (var i = 0; i < pedidos.Count; i++)
            if (!existentes.Contains(pedidos[i].FornecedorId!.Value))
                validacao.Errors.Add(new($"fornecedores[{i}].fornecedorId", "Fornecedor não encontrado ou excluído."));
        if (validacao.Errors.Count > 0) return Respostas.Invalido(validacao);

        var atuais = await banco.InsumoFornecedores.AsNoTracking().Where(v => v.InsumoId == id).ToListAsync(ct);
        // Sem a embalagem no corpo, fica a que já estava: quem não conhece o campo não a apaga. Ligação nova começa em 1.
        var novos = pedidos.Select(f => new InsumoFornecedor(id, f.FornecedorId!.Value, f.CodigoFornecedor, f.UltimoCusto, f.Preferido,
            f.QuantidadePorEmbalagem ?? atuais.FirstOrDefault(a => a.FornecedorId == f.FornecedorId)?.QuantidadePorEmbalagem ?? 1m)).ToList();
        if (!MesmaLista(atuais, novos))
        {
            // Apaga e regrava na mesma transação; a versão do insumo serve de trava contra dois PUTs ao mesmo tempo.
            await using var transacao = await banco.Database.BeginTransactionAsync(ct);
            try
            {
                await banco.InsumoFornecedores.Where(v => v.InsumoId == id).ExecuteDeleteAsync(ct);
                banco.InsumoFornecedores.AddRange(novos);
                insumo.FornecedoresMudaram(relogio.GetUtcNow());
                await banco.SaveChangesAsync(ct);
                await transacao.CommitAsync(ct);
            }
            catch (DbUpdateConcurrencyException)
            {
                return Respostas.VersaoAntiga();
            }
        }
        return Results.Ok(await Montar(banco, insumo, ct));
    }

    private static bool MesmaLista(List<InsumoFornecedor> atuais, List<InsumoFornecedor> novos) =>
        atuais.Count == novos.Count && novos.All(n => atuais.Any(a => a.FornecedorId == n.FornecedorId
            && a.CodigoFornecedor == n.CodigoFornecedor && a.UltimoCusto == n.UltimoCusto && a.Preferido == n.Preferido && a.QuantidadePorEmbalagem == n.QuantidadePorEmbalagem));
}
