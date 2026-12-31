using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Estoque.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Estoque.Entrega;

/// <summary>
/// Inventário: a contagem vira saldo por ajustes só do que diferiu (RN82). Os insumos são travados em ordem de id, a mesma
/// trava dos lançamentos à mão, e o saldo que mudou desde a leitura recusa a contagem inteira. A carga inicial é o primeiro.
/// </summary>
public sealed class InventarioRotas : IRotas
{
    private const int MaximoDaChave = 64;
    private const string IndiceDaChave = "inventario_chave_unica";
    private const string MotivoPadrao = "Inventário";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/estoque/inventarios")
            .WithTags("Estoque")
            .RequireAuthorization("papeleiro_ou_estoque")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapPost("/", Contar)
            .WithName("RegistrarInventario")
            .WithSummary("Grava a contagem e ajusta só as diferenças. Exige Idempotency-Key. 409 se o saldo mudou desde a leitura (lista em itens).")
            .Produces<InventarioResposta>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        grupo.MapGet("/{id:guid}", Obter)
            .WithName("ObterInventario")
            .WithSummary("A contagem, com o saldo que o sistema tinha em cada insumo.")
            .Produces<InventarioResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> Contar(InventarioEntrada corpo, [FromHeader(Name = "Idempotency-Key")] string? chave,
        IValidator<InventarioEntrada> validador, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        chave = Normalizacao.TextoOuNulo(chave);
        if (chave is null || chave.Length > MaximoDaChave)
            validacao.Errors.Add(new("chaveIdempotencia", $"Envie o cabeçalho Idempotency-Key, com até {MaximoDaChave} letras."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        var itens = corpo.Itens!;
        var ids = itens.Select(i => i.InsumoId!.Value).Distinct().ToArray();
        var contadoEm = Inventario.Instante(corpo.ContadoEm!.Value);
        var observacao = Normalizacao.TextoOuNulo(corpo.Observacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        // Sempre em ordem de id: duas contagens (ou um recebimento) não se cruzam.
        await banco.Database.ExecuteSqlAsync($"SELECT 1 FROM insumo WHERE id = ANY ({ids}) ORDER BY id FOR UPDATE", ct);

        // O excluído também se conta: é como se zera o saldo que sobrou.
        var insumos = await banco.Insumos.IgnoreQueryFilters().AsNoTracking().Where(i => ids.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
        var vistos = new HashSet<Guid>();
        for (var n = 0; n < itens.Count; n++)
        {
            var insumoId = itens[n].InsumoId!.Value;
            if (!insumos.ContainsKey(insumoId)) validacao.Errors.Add(new($"itens[{n}].insumoId", "Insumo não encontrado."));
            else if (!vistos.Add(insumoId)) validacao.Errors.Add(new($"itens[{n}].insumoId", "Insumo repetido."));
        }
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        // A repetição vem antes do saldo: o que já foi gravado continua respondendo igual.
        if (await banco.Set<Inventario>().AsNoTracking().SingleOrDefaultAsync(i => i.Chave == chave, ct) is { } gravado)
        {
            var contados = await banco.Set<InventarioItem>().AsNoTracking().Where(i => i.InventarioId == gravado.Id).ToListAsync(ct);
            var igual = gravado.ContadoEm == contadoEm && gravado.Observacao == observacao && contados.Count == itens.Count
                && itens.All(i => contados.Any(c => c.InsumoId == i.InsumoId && c.Contado == i.Contado && c.SaldoSistema == i.SaldoVisto));
            return igual ? await CriadoAsync(banco, gravado.Id, ct) : ChaveReusada();
        }

        var saldos = await banco.MovimentosEstoque.Where(m => ids.Contains(m.InsumoId))
            .GroupBy(m => m.InsumoId).Select(g => new { g.Key, Soma = g.Sum(m => m.Quantidade) })
            .ToDictionaryAsync(g => g.Key, g => g.Soma, ct);
        var mudados = itens.Where(i => i.SaldoVisto != saldos.GetValueOrDefault(i.InsumoId!.Value))
            .Select(i => new SaldoMudadoResposta(i.InsumoId!.Value, insumos[i.InsumoId.Value].Nome, i.SaldoVisto!.Value,
                saldos.GetValueOrDefault(i.InsumoId.Value)))
            .ToList();
        if (mudados.Count > 0)
            return Results.Problem(title: "O saldo mudou desde a leitura.", detail: "Confira os itens e envie de novo.",
                statusCode: StatusCodes.Status409Conflict, extensions: new Dictionary<string, object?> { ["itens"] = mudados });

        var inventario = new Inventario(contadoEm, observacao, chave!, usuario.Id);
        banco.Add(inventario);
        var agora = relogio.GetUtcNow();
        foreach (var item in itens)
        {
            var insumo = insumos[item.InsumoId!.Value];
            var saldo = saldos.GetValueOrDefault(insumo.Id);
            var contado = item.Contado!.Value;
            banco.Add(new InventarioItem(inventario.Id, insumo.Id, saldo, contado));
            if (contado != saldo)
                banco.Add(MovimentoEstoque.Ajuste(insumo.Id, contado - saldo, insumo.CustoUnitario, inventario.Id, observacao ?? MotivoPadrao,
                    usuario.Id, agora));
        }
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        // A mesma chave com outros insumos não espera a mesma trava.
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceDaChave))
        {
            return ChaveReusada();
        }
        await transacao.CommitAsync(ct);
        return await CriadoAsync(banco, inventario.Id, ct);
    }

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, CancellationToken ct) =>
        await LerAsync(banco, id, ct) is { } inventario
            ? Results.Ok(inventario)
            : Results.Problem(title: "Inventário não encontrado.", statusCode: StatusCodes.Status404NotFound);

    private static async Task<InventarioResposta?> LerAsync(MaunzDbContext banco, Guid id, CancellationToken ct)
    {
        var lido = await banco.Set<Inventario>().AsNoTracking().Where(i => i.Id == id)
            .Select(i => new { Inventario = i, Usuario = banco.Usuarios.Where(u => u.Id == i.CriadoPor).Select(u => u.Nome).FirstOrDefault() })
            .SingleOrDefaultAsync(ct);
        if (lido is null) return null;
        var itens = await (from item in banco.Set<InventarioItem>().AsNoTracking()
                           join insumo in banco.Insumos.IgnoreQueryFilters() on item.InsumoId equals insumo.Id
                           where item.InventarioId == id
                           orderby insumo.Nome, insumo.Id
                           select new { Item = item, insumo.Nome, insumo.Unidade }).ToListAsync(ct);
        return new InventarioResposta(id, lido.Inventario.ContadoEm, lido.Inventario.Observacao, lido.Usuario,
            [.. itens.Select(x => new InventarioItemResposta(x.Item.InsumoId, x.Nome, Insumos.TextoDaUnidade(x.Unidade), x.Item.SaldoSistema,
                x.Item.Contado, x.Item.Contado - x.Item.SaldoSistema))]);
    }

    private static async Task<IResult> CriadoAsync(MaunzDbContext banco, Guid id, CancellationToken ct) =>
        Results.Created($"/api/v1/estoque/inventarios/{id}", await LerAsync(banco, id, ct));

    private static IResult ChaveReusada() =>
        Results.Problem(title: "Esta chave de envio já foi usada com outros dados.", statusCode: StatusCodes.Status409Conflict);
}
