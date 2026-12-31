using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Compras.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static Maunz.Api.Modulos.Pedidos.Entrega.PedidoFluxoRotas;

namespace Maunz.Api.Modulos.Estoque.Entrega;

/// <summary>
/// Lançamentos à mão e estorno. A linha do insumo é travada antes de somar o saldo, uma por transação: duas saídas ao
/// mesmo tempo se enfileiram e o saldo não fica negativo (RN83).
/// </summary>
public sealed class MovimentoRotas : IRotas
{
    private const int MaximoDaChave = 64;
    private const string IndiceDaChave = "movimento_estoque_chave_unica";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/estoque")
            .WithTags("Estoque")
            .RequireAuthorization("papeleiro_ou_estoque")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        grupo.MapPost("/{insumoId:guid}/movimentos", Lancar)
            .WithName("LancarMovimento")
            .WithSummary("Registra saída, perda ou sobra. Exige o cabeçalho Idempotency-Key; repetir com os mesmos dados não grava de novo.")
            .Produces<MovimentoResposta>(StatusCodes.Status201Created);

        grupo.MapPost("/movimentos/{id:guid}/estorno", Estornar)
            .WithName("EstornarMovimento")
            .WithSummary("Desfaz saída, perda, sobra ou ajuste com um movimento de sinal oposto. Entrada de compra não se estorna por aqui.")
            .Produces<MovimentoResposta>(StatusCodes.Status201Created);
    }

    private static async Task<IResult> Lancar(Guid insumoId, MovimentoEntrada corpo, [FromHeader(Name = "Idempotency-Key")] string? chave,
        IValidator<MovimentoEntrada> validador, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        chave = Normalizacao.TextoOuNulo(chave);
        if (chave is null || chave.Length > MaximoDaChave)
            validacao.Errors.Add(new("chaveIdempotencia", $"Envie o cabeçalho Idempotency-Key, com até {MaximoDaChave} letras."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        var tipo = MovimentoValidador.Tipo(corpo.Tipo)!.Value;
        var quantidade = MovimentoEstoque.ComSinal(tipo, corpo.Quantidade!.Value);
        var observacao = Normalizacao.TextoOuNulo(corpo.Observacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        await TravarAsync(banco, insumoId, ct);
        // O excluído ainda aceita lançamento: é como se zera o saldo que sobrou.
        var insumo = await banco.Insumos.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(i => i.Id == insumoId, ct);
        if (insumo is null) return Results.Problem(title: "Insumo não encontrado.", statusCode: StatusCodes.Status404NotFound);

        // A repetição vem antes do saldo: o que já foi gravado continua respondendo igual.
        if (await banco.MovimentosEstoque.AsNoTracking().SingleOrDefaultAsync(m => m.ChaveIdempotencia == chave, ct) is { } gravado)
            return gravado.InsumoId == insumoId && gravado.Tipo == tipo && gravado.Quantidade == quantidade && gravado.Observacao == observacao
                ? await CriadoAsync(banco, gravado, ct)
                : ChaveReusada();

        if (quantidade < 0 && await SaldoAsync(banco, insumoId, ct) + quantidade < 0)
            return Campo("quantidade", "A quantidade passa do saldo em estoque.");

        var movimento = MovimentoEstoque.Manual(insumoId, tipo, corpo.Quantidade.Value, insumo.CustoUnitario, observacao, chave!, usuario.Id,
            relogio.GetUtcNow());
        banco.Add(movimento);
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        // A mesma chave em outro insumo não espera a mesma trava.
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceDaChave))
        {
            return ChaveReusada();
        }
        await transacao.CommitAsync(ct);
        return await CriadoAsync(banco, movimento, ct);
    }

    private static async Task<IResult> Estornar(Guid id, EstornoDeMovimentoEntrada corpo, IValidator<EstornoDeMovimentoEntrada> validador,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        // O livro só se inclui: o original pode ser lido antes da trava.
        var original = await banco.MovimentosEstoque.AsNoTracking().SingleOrDefaultAsync(m => m.Id == id, ct);
        if (original is null) return Results.Problem(title: "Movimento não encontrado.", statusCode: StatusCodes.Status404NotFound);
        if (!original.Estornavel) return Recusado("Este tipo de movimento não se estorna por aqui.");

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        await TravarAsync(banco, original.InsumoId, ct);
        if (await banco.MovimentosEstoque.AnyAsync(m => m.EstornaId == id, ct)) return Recusado("Este movimento já foi estornado.");
        if (original.Quantidade > 0 && await SaldoAsync(banco, original.InsumoId, ct) - original.Quantidade < 0)
            return Recusado("O estorno deixaria o saldo negativo.");

        var estorno = original.Estornar(corpo.Motivo!.Trim(), usuario.Id, relogio.GetUtcNow());
        banco.Add(estorno);
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return await CriadoAsync(banco, estorno, ct);
    }

    private static Task TravarAsync(MaunzDbContext banco, Guid insumoId, CancellationToken ct) =>
        banco.Database.ExecuteSqlAsync($"SELECT 1 FROM insumo WHERE id = {insumoId} FOR UPDATE", ct);

    private static Task<decimal> SaldoAsync(MaunzDbContext banco, Guid insumoId, CancellationToken ct) =>
        banco.MovimentosEstoque.Where(m => m.InsumoId == insumoId).SumAsync(m => m.Quantidade, ct);

    private static async Task<IResult> CriadoAsync(MaunzDbContext banco, MovimentoEstoque movimento, CancellationToken ct)
    {
        var lidos = await EstoqueRotas.LerAsync(banco, banco.MovimentosEstoque.AsNoTracking().Where(m => m.Id == movimento.Id), ct);
        return Results.Created($"/api/v1/estoque/{movimento.InsumoId}/movimentos", lidos.Single());
    }

    private static IResult Recusado(string mensagem) => Results.Problem(title: mensagem, statusCode: StatusCodes.Status409Conflict);

    private static IResult ChaveReusada() => Recusado("Esta chave de envio já foi usada com outros dados.");
}
