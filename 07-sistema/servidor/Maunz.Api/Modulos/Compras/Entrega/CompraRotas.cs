using System.Data;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Compras.Entrega;

public sealed class CompraRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/compras")
            .WithTags("Compras")
            .RequireAuthorization("papeleiro_ou_estoque")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/necessidades", Necessidades)
            .WithName("ListarNecessidadesDeCompra")
            .WithSummary("O que comprar para os pedidos com sinal pago e em produção, por fornecedor preferido (incluirMinimo soma o estoque mínimo).")
            .Produces<NecessidadesResposta>();
    }

    private static async Task<IResult> Necessidades(MaunzDbContext banco, CancellationToken ct, bool incluirMinimo = false)
    {
        // Um retrato só: um recebimento no meio das leituras contaria no saldo e no que falta receber.
        await using var transacao = await banco.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);

        // O pedido já baixado saiu do saldo: contar o consumo de novo compraria a mais (CA133). Vale para qualquer versão dele.
        var baixados = from m in banco.MovimentosEstoque
                       join i in banco.Itens on m.ItemId equals (Guid?)i.Id
                       join v in banco.PedidoVersoes on i.VersaoId equals v.Id
                       select v.PedidoId;
        var itens = from p in banco.Pedidos
                    where (p.Status == StatusPedido.AguardandoSinal || p.Status == StatusPedido.SinalPago || p.Status == StatusPedido.EmProducao)
                        && !baixados.Contains(p.Id)
                    join i in banco.Itens on p.VersaoVigenteId equals (Guid?)i.VersaoId
                    select new { p.Id, p.Numero, p.Status, ItemId = i.Id, i.Sequencia };
        var consumos = await (from i in itens
                              join c in banco.ItemConsumos on i.ItemId equals c.ItemId
                              group c.Quantidade by new { i.Id, i.Numero, Previsao = i.Status == StatusPedido.AguardandoSinal, c.InsumoId } into g
                              select new { g.Key.Id, g.Key.Numero, g.Key.Previsao, g.Key.InsumoId, Quantidade = g.Sum() }).ToListAsync(ct);
        var semConsumo = (await itens
                .Where(i => i.Status != StatusPedido.AguardandoSinal && !banco.ItemConsumos.Any(c => c.ItemId == i.ItemId))
                .OrderBy(i => i.Numero).ThenBy(i => i.Sequencia)
                .ToListAsync(ct))
            .Select(i => new ItemSemConsumoResposta(i.Id, i.Numero, i.Sequencia)).ToList();

        var saldos = await banco.MovimentosEstoque.GroupBy(m => m.InsumoId)
            .Select(g => new { g.Key, Total = g.Sum(m => m.Quantidade) }).ToDictionaryAsync(x => x.Key, x => x.Total, ct);
        // Rascunho não conta: o fornecedor ainda não recebeu o pedido.
        var pendentes = await (from c in banco.Compras
                               where c.Status == StatusCompra.Enviada || c.Status == StatusCompra.RecebidaParcial
                               join i in banco.CompraItens on c.Id equals i.CompraId
                               select new
                               {
                                   i.InsumoId,
                                   i.QuantidadeTotal,
                                   Recebido = banco.MovimentosEstoque.Where(m => m.CompraItemId == i.Id).Sum(m => m.Quantidade),
                               }).ToListAsync(ct);
        var aReceber = pendentes.GroupBy(x => x.InsumoId).ToDictionary(g => g.Key, g => g.Sum(x => Math.Max(0m, x.QuantidadeTotal - x.Recebido)));

        // Insumo excluído ainda aparece se um pedido o consome; o mínimo só vale para os ativos.
        var consumidos = consumos.Select(c => c.InsumoId).Distinct().ToList();
        var insumos = await banco.Insumos.IgnoreQueryFilters().AsNoTracking()
            .Where(i => consumidos.Contains(i.Id) || (incluirMinimo && i.ExcluidoEm == null && i.EstoqueMinimo > 0))
            .OrderBy(i => i.Nome).ThenBy(i => i.Id).ToListAsync(ct);
        var ids = insumos.Select(i => i.Id).ToList();
        // Fornecedor excluído fica de fora pelo filtro: o insumo conta como sem fornecedor.
        var preferidos = await (from v in banco.InsumoFornecedores
                                join f in banco.Fornecedores on v.FornecedorId equals f.Id
                                where v.Preferido && ids.Contains(v.InsumoId)
                                select new { v.InsumoId, v.QuantidadePorEmbalagem, Fornecedor = f }).AsNoTracking().ToDictionaryAsync(x => x.InsumoId, ct);

        var daVez = consumos.Where(c => !c.Previsao).ToLookup(c => c.InsumoId);
        var previstos = consumos.Where(c => c.Previsao).ToLookup(c => c.InsumoId);
        var linhas = new List<(Guid? FornecedorId, NecessidadeResposta Linha)>();
        foreach (var insumo in insumos)
        {
            var consumo = daVez[insumo.Id].Sum(c => c.Quantidade);
            var saldo = saldos.GetValueOrDefault(insumo.Id);
            var transito = aReceber.GetValueOrDefault(insumo.Id);
            var minimo = incluirMinimo && insumo.ExcluidoEm is null ? insumo.EstoqueMinimo : 0m;
            var necessidade = Necessidade.Calcular(consumo, saldo, transito, minimo);
            if (necessidade == 0) continue;

            var preferido = preferidos.GetValueOrDefault(insumo.Id);
            decimal? embalagens = preferido is null ? null : Necessidade.Embalagens(necessidade, preferido.QuantidadePorEmbalagem);
            linhas.Add((preferido?.Fornecedor.Id, new(insumo.Id, insumo.Nome, Insumos.TextoDaUnidade(insumo.Unidade), consumo, saldo, transito,
                insumo.EstoqueMinimo, necessidade, preferido?.QuantidadePorEmbalagem, embalagens,
                embalagens * preferido?.QuantidadePorEmbalagem ?? necessidade,
                daVez[insumo.Id].OrderBy(c => c.Numero).Select(c => new PedidoAtendidoResposta(c.Id, c.Numero, c.Quantidade)).ToList())));
        }

        var porFornecedor = linhas.ToLookup(l => l.FornecedorId, l => l.Linha);
        var fornecedores = preferidos.Values.Select(x => x.Fornecedor).DistinctBy(f => f.Id)
            .Where(f => porFornecedor.Contains(f.Id))
            .OrderBy(f => f.Nome).ThenBy(f => f.Id)
            .Select(f => new FornecedorNecessidadeResposta(f.Id, f.Nome, f.PrazoEntregaDias, f.CondicaoPagamento, porFornecedor[f.Id].ToList()))
            .ToList();
        var previsao = insumos.Where(i => previstos.Contains(i.Id))
            .Select(i => new PrevisaoResposta(i.Id, i.Nome, Insumos.TextoDaUnidade(i.Unidade), previstos[i.Id].Sum(c => c.Quantidade)))
            .ToList();
        return Results.Ok(new NecessidadesResposta(fornecedores, porFornecedor[null].ToList(), previsao, semConsumo));
    }
}
