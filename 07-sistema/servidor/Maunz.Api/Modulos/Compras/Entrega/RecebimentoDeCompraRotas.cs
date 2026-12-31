using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pagar.Aplicacao;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static Maunz.Api.Modulos.Compras.Entrega.PedidoAoFornecedorRotas;

namespace Maunz.Api.Modulos.Compras.Entrega;

/// <summary>
/// Chegada do material: trava a compra e grava o recebimento, a entrada no estoque, o último custo (RN80), a conta a pagar
/// (RN90) e a situação na mesma transação.
/// </summary>
public sealed class RecebimentoDeCompraRotas : IRotas
{
    private const int MaximoDaChave = 64;
    private const string IndiceDaChave = "compra_recebimento_chave_unica";

    public void Mapear(IEndpointRouteBuilder rotas) =>
        rotas.MapPost("/api/v1/compras/{id:guid}/recebimentos", Receber)
            .RequireAuthorization("papeleiro_ou_estoque")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Compras")
            .WithName("ReceberCompra")
            .WithSummary("Recebe a compra enviada, toda ou em parte. Exige o cabeçalho Idempotency-Key; repetir com os mesmos dados não grava de novo.")
            .Produces<CompraResposta>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

    private static async Task<IResult> Receber(Guid id, CompraRecebimentoEntrada corpo, [FromHeader(Name = "Idempotency-Key")] string? chave,
        IValidator<CompraRecebimentoEntrada> validador, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        chave = Normalizacao.TextoOuNulo(chave);
        if (chave is null || chave.Length > MaximoDaChave)
            validacao.Errors.Add(new("chaveIdempotencia", $"Envie o cabeçalho Idempotency-Key, com até {MaximoDaChave} letras."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        var recebidoEm = corpo.RecebidoEm!.Value;
        var chegou = corpo.Itens!;

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        await banco.Database.ExecuteSqlAsync($"SELECT 1 FROM compra WHERE id = {id} FOR UPDATE", ct);
        // A mesma trava dos lançamentos e do inventário, em ordem de id: a entrada não se cruza com uma contagem (CA129).
        await banco.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM insumo WHERE id IN (SELECT insumo_id FROM compra_item WHERE compra_id = {id}) ORDER BY id FOR UPDATE", ct);
        var compra = await banco.Compras.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (compra is null) return NaoEncontrada();

        // A repetição vem antes das regras: o que já foi gravado continua respondendo igual.
        if (await banco.CompraRecebimentos.AsNoTracking().SingleOrDefaultAsync(r => r.ChaveIdempotencia == chave, ct) is { } gravado)
        {
            var entradas = await banco.MovimentosEstoque.Where(m => m.CompraRecebimentoId == gravado.Id)
                .Select(m => new { m.CompraItemId, m.Quantidade }).ToListAsync(ct);
            var igual = gravado.CompraId == id && gravado.RecebidoEm == recebidoEm && entradas.Count == chegou.Count
                && chegou.All(c => entradas.Any(e => e.CompraItemId == c.ItemId && e.Quantidade == c.Quantidade));
            return igual ? await RecebidaAsync(banco, id, ct) : ChaveReusada();
        }

        if (compra.Status is not (StatusCompra.Enviada or StatusCompra.RecebidaParcial))
            return Recusada("Só compra enviada e ainda não recebida por inteiro aceita recebimento.");

        var agora = relogio.GetUtcNow();
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        if (recebidoEm > papelaria.Hoje(agora)) validacao.Errors.Add(new("recebidoEm", "A data do recebimento não pode ser futura."));

        var itens = await banco.CompraItens.AsNoTracking().Where(i => i.CompraId == id).ToDictionaryAsync(i => i.Id, ct);
        var recebido = await banco.MovimentosEstoque.Where(m => itens.Keys.Contains(m.CompraItemId!.Value))
            .GroupBy(m => m.CompraItemId!.Value).Select(g => new { g.Key, Soma = g.Sum(m => m.Quantidade) })
            .ToDictionaryAsync(g => g.Key, g => g.Soma, ct);

        var recebimento = new CompraRecebimento(id, recebidoEm, chave!, usuario.Id, agora);
        var entradasNovas = new List<(CompraItem Item, decimal Quantidade)>();
        var vistos = new HashSet<Guid>();
        for (var n = 0; n < chegou.Count; n++)
        {
            var itemId = chegou[n].ItemId!.Value;
            var quantidade = chegou[n].Quantidade!.Value;
            if (!itens.TryGetValue(itemId, out var item)) validacao.Errors.Add(new($"itens[{n}].itemId", "Item não é desta compra."));
            else if (!vistos.Add(itemId)) validacao.Errors.Add(new($"itens[{n}].itemId", "Item repetido."));
            else
            {
                if (!corpo.ConfirmarExcedente && quantidade > Math.Max(0m, item.QuantidadeTotal - recebido.GetValueOrDefault(itemId)))
                    validacao.Errors.Add(new($"itens[{n}].quantidade", "Passa do que falta receber. Confirme o excedente para registrar."));
                entradasNovas.Add((item, quantidade));
                recebido[itemId] = recebido.GetValueOrDefault(itemId) + quantidade;
            }
        }
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        banco.Add(recebimento);
        banco.AddRange(entradasNovas.Select(e => new MovimentoEstoque(e.Item.InsumoId, TipoMovimento.EntradaCompra, e.Quantidade,
            e.Item.CustoUnitario, recebimento.Id, e.Item.Id, null, usuario.Id, agora)));
        compra.Receber(itens.Values.All(i => recebido.GetValueOrDefault(i.Id) >= i.QuantidadeTotal), agora);
        await ContasDeCompra.GerarAsync(banco, compra, itens.Values.Sum(i => i.PrecoTotal), recebidoEm, agora, ct);
        await AtualizarCustosAsync(banco, compra.FornecedorId, entradasNovas.Select(e => e.Item).ToList(), agora, ct);

        try
        {
            await banco.SaveChangesAsync(ct);
        }
        // A mesma chave em outra compra não espera a mesma trava.
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceDaChave))
        {
            return ChaveReusada();
        }
        await transacao.CommitAsync(ct);
        return await RecebidaAsync(banco, id, ct);
    }

    /// <summary>O último custo vale para o insumo e para o fornecedor dele. Item de preço zero (brinde) não muda o custo.</summary>
    private static async Task AtualizarCustosAsync(MaunzDbContext banco, Guid fornecedorId, List<CompraItem> itens, DateTimeOffset agora,
        CancellationToken ct)
    {
        var custos = itens.Where(i => i.PrecoTotal > 0).ToDictionary(i => i.InsumoId, i => i.CustoUnitario);
        var ids = custos.Keys.ToArray();
        var insumos = await banco.Insumos.IgnoreQueryFilters().Where(i => ids.Contains(i.Id)).ToListAsync(ct);
        var vinculos = await banco.InsumoFornecedores.Where(v => v.FornecedorId == fornecedorId && ids.Contains(v.InsumoId)).ToListAsync(ct);
        foreach (var insumo in insumos)
        {
            var custo = custos[insumo.Id];
            var vinculo = vinculos.FirstOrDefault(v => v.InsumoId == insumo.Id && v.UltimoCusto != custo);
            vinculo?.Comprado(custo);
            if (vinculo is not null || insumo.CustoUnitario != custo) insumo.Comprado(custo, vinculo is not null, agora);
        }
    }

    private static async Task<IResult> RecebidaAsync(MaunzDbContext banco, Guid id, CancellationToken ct) =>
        Results.Created($"/api/v1/compras/{id}", await CarregarAsync(banco, id, ct));

    private static IResult ChaveReusada() => Recusada("Esta chave de envio já foi usada com outros dados.");
}
