using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio.Formulas;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>
/// Fichas técnicas dos modelos. A ficha é imutável: editar é enviar uma ficha nova (próximo número do modelo) e a antiga fica como estava.
/// Só uma ficha por modelo é a vigente.
/// </summary>
public sealed class FichaRotas : IRotas
{

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1")
            .WithTags("Fichas técnicas")
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/modelos/{id:guid}/fichas", Listar)
            .WithName("ListarFichasDoModelo")
            .WithSummary("As fichas do modelo, da mais nova para a mais antiga, com os itens (tamanho até 100).")
            .Produces<ListaPaginada<FichaResposta>>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapPost("/modelos/{id:guid}/fichas", Criar)
            .WithName("CriarFichaDoModelo")
            .WithSummary("Envia uma ficha nova, com o próximo número do modelo. Nasce não vigente; a anterior não muda.")
            .Produces<FichaResposta>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapPost("/fichas/{id:guid}/vigencia", TornarVigente)
            .WithName("TornarFichaVigente")
            .WithSummary("Faz desta a ficha vigente do modelo, trocando a anterior. Repetir não tem efeito novo.")
            .Produces<FichaResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static IResult ModeloNaoEncontrado() => Results.Problem(title: "Modelo não encontrado.", statusCode: StatusCodes.Status404NotFound);

    /// <summary>Itens das fichas dadas, com o nome do insumo (mesmo excluído: a ficha antiga continua legível), numa ordem estável.</summary>
    private static async Task<ILookup<Guid, FichaItemResposta>> CarregarItens(MaunzDbContext banco, IReadOnlyCollection<Guid> fichas, CancellationToken ct)
    {
        var linhas = await (from i in banco.FichaItens.AsNoTracking()
                            join n in banco.Insumos.IgnoreQueryFilters().AsNoTracking() on i.InsumoId equals n.Id
                            where fichas.Contains(i.FichaId)
                            orderby n.Nome, i.Origem, i.OpcaoId, i.Id
                            select new { i.FichaId, Resposta = new FichaItemResposta(i.Id, i.InsumoId, n.Nome, i.Origem.ToString(), i.OpcaoId, i.TipoConsumo.ToString(), i.Quantidade, i.Formula) })
            .ToListAsync(ct);
        return linhas.ToLookup(l => l.FichaId, l => l.Resposta with { Origem = l.Resposta.Origem.ToLowerInvariant(), Tipo = l.Resposta.Tipo.ToLowerInvariant() });
    }

    private static async Task<FichaResposta> Montar(MaunzDbContext banco, FichaTecnica ficha, CancellationToken ct) =>
        FichaResposta.De(ficha, (await CarregarItens(banco, [ficha.Id], ct))[ficha.Id].ToList());

    private static async Task<IResult> Listar(Guid id, MaunzDbContext banco, CancellationToken ct, int? pagina = null, int? tamanho = null)
    {
        if (!await banco.Modelos.AnyAsync(m => m.Id == id, ct)) return ModeloNaoEncontrado();
        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        var consulta = banco.Fichas.AsNoTracking().Where(f => f.ModeloId == id);
        var total = await consulta.CountAsync(ct);
        var fichas = await consulta.OrderByDescending(f => f.Numero).Skip((numero - 1) * itensPorPagina).Take(itensPorPagina).ToListAsync(ct);
        var itens = await CarregarItens(banco, fichas.Select(f => f.Id).ToList(), ct);
        return Results.Ok(new ListaPaginada<FichaResposta>(fichas.Select(f => FichaResposta.De(f, itens[f.Id].ToList())).ToList(), total, numero, itensPorPagina));
    }

    private static async Task<IResult> Criar(Guid id, FichaEntrada corpo, IValidator<FichaEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        if (!await banco.Modelos.AnyAsync(m => m.Id == id, ct)) return ModeloNaoEncontrado();

        var pedidos = dados.Itens!;
        await ConferirReferenciasAsync(banco, id, pedidos, validacao, ct);
        if (validacao.Errors.Count > 0) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        await TravarModeloAsync(banco, id, ct);
        var ultimo = await banco.Fichas.IgnoreQueryFilters().Where(f => f.ModeloId == id).MaxAsync(f => (short?)f.Numero, ct) ?? 0;
        var ficha = new FichaTecnica(id, (short)(ultimo + 1), false, dados.Observacao, null, relogio.GetUtcNow());
        banco.Fichas.Add(ficha);
        banco.FichaItens.AddRange(pedidos.Select(i => new FichaTecnicaItem(Guid.CreateVersion7(), ficha.Id, i.InsumoId!.Value,
            Estrutura.LerEnum<OrigemConsumo>(i.Origem)!.Value, i.OpcaoId, i.Formula is null ? TipoConsumo.Fixo : TipoConsumo.Formula, i.Quantidade, i.Formula)));
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Created($"/api/v1/modelos/{id}/fichas", await Montar(banco, ficha, ct));
    }

    /// <summary>Fila por modelo: até o fim da transação, só um pedido por vez numera fichas ou troca a vigente dele.</summary>
    private static Task TravarModeloAsync(MaunzDbContext banco, Guid modeloId, CancellationToken ct) =>
        banco.Database.ExecuteSqlAsync($"SELECT 1 FROM modelo WHERE id = {modeloId} FOR NO KEY UPDATE", ct);

    /// <summary>Insumo existente e não excluído; opção tem de ser de uma parte deste modelo.</summary>
    private static async Task ConferirReferenciasAsync(MaunzDbContext banco, Guid modeloId, List<FichaItemEntrada> pedidos, FluentValidation.Results.ValidationResult validacao, CancellationToken ct)
    {
        var insumos = pedidos.Select(i => i.InsumoId!.Value).Distinct().ToList();
        var existentes = await banco.Insumos.Where(i => insumos.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Unidade, ct);
        var opcoes = pedidos.Where(i => i.OpcaoId is not null).Select(i => i.OpcaoId!.Value).Distinct().ToList();
        var doModelo = (await (from o in banco.Opcoes where opcoes.Contains(o.Id) join p in banco.Partes on o.ParteId equals p.Id where p.ModeloId == modeloId select o.Id).ToListAsync(ct)).ToHashSet();
        for (var n = 0; n < pedidos.Count; n++)
        {
            if (!existentes.TryGetValue(pedidos[n].InsumoId!.Value, out var unidade)) validacao.Errors.Add(new($"itens[{n}].insumoId", "Insumo não encontrado ou excluído."));
            else if (pedidos[n].Formula is { } nome && Formulas.Registro[nome].Unidade != unidade)
                validacao.Errors.Add(new($"itens[{n}].formula", $"A fórmula {Formulas.Registro[nome].NomeLegivel} calcula em {PorExtenso(Formulas.Registro[nome].Unidade)}, mas o insumo é medido em {PorExtenso(unidade)}."));
            if (pedidos[n].OpcaoId is { } opcao && !doModelo.Contains(opcao)) validacao.Errors.Add(new($"itens[{n}].opcaoId", "A opção não pertence a este modelo."));
        }
    }

    private static string PorExtenso(UnidadeMedida unidade) => unidade switch
    {
        UnidadeMedida.Un => "unidades",
        UnidadeMedida.M => "metros",
        UnidadeMedida.G => "gramas",
        UnidadeMedida.Kg => "quilos",
        UnidadeMedida.Folha => "folhas",
        _ => throw new ArgumentOutOfRangeException(nameof(unidade)),
    };

    private static async Task<IResult> TornarVigente(Guid id, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var modeloId = await banco.Fichas.Where(f => f.Id == id && banco.Modelos.Any(m => m.Id == f.ModeloId)).Select(f => (Guid?)f.ModeloId).SingleOrDefaultAsync(ct);
        if (modeloId is null) return Results.Problem(title: "Ficha não encontrada.", statusCode: StatusCodes.Status404NotFound);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        await TravarModeloAsync(banco, modeloId.Value, ct);
        var ficha = await banco.Fichas.SingleAsync(f => f.Id == id, ct);
        if (ficha.Vigente) return Results.Ok(await Montar(banco, ficha, ct)); // repetir não muda nada (nem a auditoria)

        // A antiga sai e a nova entra em duas gravações: o índice único não aceita as duas vigentes ao mesmo tempo.
        var agora = relogio.GetUtcNow();
        foreach (var antiga in await banco.Fichas.Where(f => f.ModeloId == modeloId && f.Vigente).ToListAsync(ct))
            antiga.DefinirVigente(false, agora);
        await banco.SaveChangesAsync(ct);
        ficha.DefinirVigente(true, agora);
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Ok(await Montar(banco, ficha, ct));
    }
}
