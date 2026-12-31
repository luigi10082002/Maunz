using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Estoque.Entrega;

/// <summary>Consultas do estoque. O saldo é sempre a soma dos movimentos (RN82); o insumo excluído continua legível.</summary>
public sealed class EstoqueRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/estoque")
            .WithTags("Estoque")
            .RequireAuthorization("papeleiro_ou_estoque")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", Saldos)
            .WithName("ListarEstoque")
            .WithSummary("Saldo por insumo, em ordem de nome (q busca no nome; baixo=true só os abaixo do mínimo; tamanho até 100). O excluído aparece enquanto tiver saldo.")
            .Produces<ListaPaginada<SaldoResposta>>();

        grupo.MapGet("/{insumoId:guid}/movimentos", Extrato)
            .WithName("ExtratoDoInsumo")
            .WithSummary("Movimentos do insumo, o mais novo primeiro (de, ate e tipo opcionais; tamanho até 100).")
            .Produces<ListaPaginada<MovimentoResposta>>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> Saldos(MaunzDbContext banco, CancellationToken ct, string? q = null, bool? baixo = null,
        int? pagina = null, int? tamanho = null)
    {
        var insumos = banco.Insumos.IgnoreQueryFilters().AsNoTracking();
        if (Normalizacao.TextoOuNulo(q) is { } busca)
        {
            var padrao = Respostas.Contem(busca);
            insumos = insumos.Where(i => EF.Functions.ILike(i.Nome, padrao, "\\"));
        }
        var consulta = ComSaldo(banco, insumos);
        if (baixo is { } soBaixo) consulta = PorBaixo(consulta, soBaixo);

        var (numero, porPagina) = Respostas.Limites(pagina, tamanho);
        var total = await consulta.CountAsync(ct);
        var linhas = await consulta.OrderBy(x => x.Insumo.Nome).ThenBy(x => x.Insumo.Id)
            .Skip((numero - 1) * porPagina).Take(porPagina).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<SaldoResposta>(
            [.. linhas.Select(x => new SaldoResposta(x.Insumo.Id, x.Insumo.Nome, Insumos.TextoDaUnidade(x.Insumo.Unidade), x.Saldo,
                x.Insumo.EstoqueMinimo, x.Insumo.ExcluidoEm is null && x.Saldo < x.Insumo.EstoqueMinimo, x.Insumo.ExcluidoEm is not null))],
            total, numero, porPagina));
    }

    internal sealed class InsumoComSaldo
    {
        public required Insumo Insumo { get; init; }
        public decimal Saldo { get; init; }
    }

    private static IQueryable<InsumoComSaldo> ComSaldo(MaunzDbContext banco, IQueryable<Insumo> insumos) =>
        insumos
            .Select(i => new InsumoComSaldo
            {
                Insumo = i,
                Saldo = banco.MovimentosEstoque.Where(m => m.InsumoId == i.Id).Sum(m => m.Quantidade),
            })
            .Where(x => x.Insumo.ExcluidoEm == null || x.Saldo != 0);

    private static IQueryable<InsumoComSaldo> PorBaixo(IQueryable<InsumoComSaldo> consulta, bool baixo) =>
        consulta.Where(x => (x.Insumo.ExcluidoEm == null && x.Saldo < x.Insumo.EstoqueMinimo) == baixo);

    /// <summary>Os insumos abaixo do mínimo (também usada no painel).</summary>
    internal static IQueryable<InsumoComSaldo> Baixos(MaunzDbContext banco) =>
        PorBaixo(ComSaldo(banco, banco.Insumos.IgnoreQueryFilters().AsNoTracking()), true);

    // Os filtros chegam como texto para o valor mal escrito virar 422 com o campo, e não 400.
    private static async Task<IResult> Extrato(Guid insumoId, MaunzDbContext banco, CancellationToken ct, string? de = null, string? ate = null,
        string? tipo = null, int? pagina = null, int? tamanho = null)
    {
        if (!await banco.Insumos.IgnoreQueryFilters().AnyAsync(i => i.Id == insumoId, ct))
            return Results.Problem(title: "Insumo não encontrado.", statusCode: StatusCodes.Status404NotFound);
        var consulta = banco.MovimentosEstoque.AsNoTracking().Where(m => m.InsumoId == insumoId);
        if (Normalizacao.TextoOuNulo(tipo) is { } nome)
        {
            var tipos = Enum.GetValues<TipoMovimento>().Where(t => PedidoRotas.Texto(t) == nome).ToList();
            if (tipos.Count == 0) return PedidoFluxoRotas.Campo("tipo", "Tipo de movimento desconhecido.");
            var escolhido = tipos[0];
            consulta = consulta.Where(m => m.Tipo == escolhido);
        }
        // Só a data é o dia da papelaria (RNF11).
        var fuso = await banco.Papelarias.Select(p => p.Fuso).SingleOrDefaultAsync(ct) ?? Papelaria.FusoPadrao;
        var zona = TimeZoneInfo.FindSystemTimeZoneById(fuso);
        if (!AdminRotas.LerData(de, zona, fimDoDia: false, out var inicio)) return PedidoFluxoRotas.Campo("de", "Data inválida (ISO 8601).");
        if (!AdminRotas.LerData(ate, zona, fimDoDia: true, out var fim)) return PedidoFluxoRotas.Campo("ate", "Data inválida (ISO 8601).");
        if (inicio > fim) return PedidoFluxoRotas.Campo("ate", "O fim é antes do começo.");
        if (inicio is { } desde) consulta = consulta.Where(m => m.CriadoEm >= desde);
        if (fim is { } ateQuando) consulta = consulta.Where(m => m.CriadoEm <= ateQuando);

        var (numero, porPagina) = Respostas.Limites(pagina, tamanho);
        var total = await consulta.CountAsync(ct);
        var linhas = await LerAsync(banco, consulta.OrderByDescending(m => m.CriadoEm).ThenByDescending(m => m.Id)
            .Skip((numero - 1) * porPagina).Take(porPagina), ct);
        return Results.Ok(new ListaPaginada<MovimentoResposta>(linhas, total, numero, porPagina));
    }

    /// <summary>Os movimentos como o extrato os mostra, com quem lançou e a compra de origem.</summary>
    internal static async Task<List<MovimentoResposta>> LerAsync(MaunzDbContext banco, IQueryable<MovimentoEstoque> movimentos, CancellationToken ct)
    {
        var linhas = await movimentos
            .Select(m => new
            {
                Movimento = m,
                Usuario = banco.Usuarios.Where(u => u.Id == m.CriadoPor).Select(u => u.Nome).FirstOrDefault(),
                Compra = (from r in banco.CompraRecebimentos
                          join c in banco.Compras on r.CompraId equals c.Id
                          where r.Id == m.CompraRecebimentoId
                          select new { c.Id, c.Numero }).FirstOrDefault(),
            })
            .ToListAsync(ct);
        return [.. linhas.Select(l => new MovimentoResposta(l.Movimento.Id, PedidoRotas.Texto(l.Movimento.Tipo), l.Movimento.Quantidade,
            l.Movimento.CustoUnitario, l.Movimento.Observacao, l.Movimento.CriadoEm, l.Usuario, l.Compra?.Id, l.Compra?.Numero,
            l.Movimento.EstornaId, l.Movimento.InventarioId))];
    }
}
