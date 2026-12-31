using FluentValidation;
using FluentValidation.Results;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pagar.Aplicacao;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Compras.Entrega;

/// <summary>Pedido ao fornecedor: montar em rascunho, enviar e cancelar. O recebimento fica em <see cref="RecebimentoDeCompraRotas"/>.</summary>
public sealed class PedidoAoFornecedorRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/compras")
            .WithTags("Compras")
            .RequireAuthorization("papeleiro_ou_estoque")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", Listar)
            .WithName("ListarCompras")
            .WithSummary("Compras, da mais nova para a mais antiga (filtros status e fornecedorId; tamanho até 100).")
            .Produces<ListaPaginada<CompraResumoResposta>>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapGet("/{id:guid}", Obter)
            .WithName("ObterCompra")
            .WithSummary("Uma compra com os itens e os pedidos atendidos.")
            .Produces<CompraResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapPost("/", Criar)
            .WithName("CriarCompra")
            .WithSummary("Cria a compra em rascunho. Os pedidos atendidos são opcionais; só com sinal pago ou em produção.")
            .Produces<CompraResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapPut("/{id:guid}", Substituir)
            .WithName("EditarCompra")
            .WithSummary("Troca os dados e os itens do rascunho. Exige a versão atual (If-Match ou campo versao).")
            .Produces<CompraResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapPost("/{id:guid}/envio", Enviar)
            .WithName("EnviarCompra")
            .WithSummary("Marca o rascunho como enviado ao fornecedor. Exige a versão atual (If-Match ou campo versao).")
            .Produces<CompraResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapPost("/{id:guid}/cancelamento", Cancelar)
            .WithName("CancelarCompra")
            .WithSummary("Cancela a compra; na enviada, o que falta receber. Exige motivo e a versão atual. Repetir devolve 200.")
            .Produces<CompraResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapDelete("/{id:guid}", Excluir)
            .WithName("ExcluirCompra")
            .WithSummary("Apaga um rascunho.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> Listar(MaunzDbContext banco, CancellationToken ct, string? status = null, Guid? fornecedorId = null,
        int? pagina = null, int? tamanho = null)
    {
        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        var consulta = banco.Compras.AsNoTracking();
        if (Normalizacao.TextoOuNulo(status) is { } texto)
        {
            var situacoes = Enum.GetValues<StatusCompra>().Where(s => SituacaoDaCompra.Texto(s) == texto).ToList();
            if (situacoes.Count == 0) return Respostas.Invalido(new([new ValidationFailure("status", "Situação desconhecida.")]));
            var situacao = situacoes[0];
            consulta = consulta.Where(c => c.Status == situacao);
        }
        if (fornecedorId is { } fornecedor) consulta = consulta.Where(c => c.FornecedorId == fornecedor);

        var total = await consulta.CountAsync(ct);
        var linhas = await consulta.OrderByDescending(c => c.Numero).Skip((numero - 1) * itensPorPagina).Take(itensPorPagina)
            .Select(c => new
            {
                Compra = c,
                Fornecedor = banco.Fornecedores.IgnoreQueryFilters().Where(f => f.Id == c.FornecedorId).Select(f => f.Nome).First(),
                Total = banco.CompraItens.Where(i => i.CompraId == c.Id).Sum(i => i.PrecoTotal),
            }).ToListAsync(ct);
        var itens = linhas.Select(l => new CompraResumoResposta(l.Compra.Id, l.Compra.Numero, l.Compra.FornecedorId, l.Fornecedor,
            SituacaoDaCompra.Texto(l.Compra.Status), l.Compra.Previsao, l.Compra.EnviadaEm, l.Total, l.Compra.Versao, l.Compra.CriadoEm)).ToList();
        return Results.Ok(new ListaPaginada<CompraResumoResposta>(itens, total, numero, itensPorPagina));
    }

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, CancellationToken ct) =>
        await CarregarAsync(banco, id, ct) is { } compra ? Results.Ok(compra) : NaoEncontrada();

    private static async Task<IResult> Criar(CompraEntrada corpo, IValidator<CompraEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var compra = new Compra(corpo.FornecedorId!.Value, corpo.Previsao, Normalizacao.TextoOuNulo(corpo.Observacao), null, relogio.GetUtcNow());
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var linhas = await MontarAsync(banco, compra, corpo.Itens!, validacao, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        banco.Add(compra);
        banco.AddRange(linhas);
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Created($"/api/v1/compras/{compra.Id}", await CarregarAsync(banco, compra.Id, ct));
    }

    private static async Task<IResult> Substituir(Guid id, CompraEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<CompraEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        var versao = LerVersao(validacao, seNaoMudou, corpo.Versao);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var compra = await banco.Compras.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (compra is null) return NaoEncontrada();
        if (compra.Versao != versao) return Respostas.VersaoAntiga();
        if (compra.Status != StatusCompra.Rascunho) return Recusada("Só o rascunho pode ser editado.");

        compra.Atualizar(corpo.FornecedorId!.Value, corpo.Previsao, Normalizacao.TextoOuNulo(corpo.Observacao), relogio.GetUtcNow());
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var linhas = await MontarAsync(banco, compra, corpo.Itens!, validacao, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        // A compra vai primeiro: trava a linha, e quem chegar junto com a mesma versão recebe 409 antes de mexer nos itens.
        if (!await SalvarAsync(banco, ct)) return Respostas.VersaoAntiga();
        // Os pedidos ligados saem junto (cascata no banco).
        await banco.CompraItens.Where(i => i.CompraId == id).ExecuteDeleteAsync(ct);
        banco.AddRange(linhas);
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Ok(await CarregarAsync(banco, id, ct));
    }

    private static async Task<IResult> Enviar(Guid id, CompraEnvioEntrada? corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = LerVersao(validacao, seNaoMudou, corpo?.Versao);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var compra = await banco.Compras.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (compra is null) return NaoEncontrada();
        if (compra.Versao != versao) return Respostas.VersaoAntiga();
        if (compra.Status != StatusCompra.Rascunho) return Recusada("Só o rascunho pode ser enviado.");
        if (!await banco.Fornecedores.AnyAsync(f => f.Id == compra.FornecedorId, ct))
        {
            validacao.Errors.Add(new("fornecedorId", "O fornecedor foi excluído."));
            return Respostas.Invalido(validacao);
        }

        compra.Enviar(relogio.GetUtcNow());
        if (!await SalvarAsync(banco, ct)) return Respostas.VersaoAntiga();
        return Results.Ok(await CarregarAsync(banco, id, ct));
    }

    private static async Task<IResult> Cancelar(Guid id, CompraCancelamentoEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = LerVersao(validacao, seNaoMudou, corpo.Versao);
        var motivo = Normalizacao.TextoOuNulo(corpo.Motivo);
        if (motivo is null) validacao.Errors.Add(new("motivo", "Informe o motivo do cancelamento."));
        else if (motivo.Length > 500) validacao.Errors.Add(new("motivo", "Use até 500 caracteres."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var compra = await banco.Compras.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (compra is null) return NaoEncontrada();
        // Já cancelada: devolve como está, sem gravar nada.
        if (compra.Status == StatusCompra.Cancelada) return Results.Ok(await CarregarAsync(banco, id, ct));
        if (compra.Versao != versao) return Respostas.VersaoAntiga();
        if (compra.Status == StatusCompra.Recebida) return Recusada("A compra já foi recebida por inteiro.");

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var agora = relogio.GetUtcNow();
        compra.Cancelar(motivo!, agora);
        await ContasDeCompra.CancelarAbertasAsync(banco, id, agora, ct);
        if (!await SalvarAsync(banco, ct)) return Respostas.VersaoAntiga();
        await transacao.CommitAsync(ct);
        return Results.Ok(await CarregarAsync(banco, id, ct));
    }

    private static async Task<IResult> Excluir(Guid id, MaunzDbContext banco, CancellationToken ct)
    {
        var compra = await banco.Compras.SingleOrDefaultAsync(c => c.Id == id, ct);
        if (compra is null) return NaoEncontrada();
        if (compra.Status != StatusCompra.Rascunho) return Recusada("Só o rascunho pode ser apagado; cancele a compra.");

        banco.Remove(compra); // itens e pedidos ligados saem em cascata
        return await SalvarAsync(banco, ct)
            ? Results.NoContent()
            : Recusada("A compra mudou enquanto era apagada. Recarregue e tente de novo.");
    }

    /// <summary>Confere no banco o que o validador não vê e monta os itens e os pedidos ligados.</summary>
    private static async Task<List<object>> MontarAsync(MaunzDbContext banco, Compra compra, List<CompraItemEntrada> itens, ValidationResult validacao,
        CancellationToken ct)
    {
        if (!await banco.Fornecedores.AnyAsync(f => f.Id == compra.FornecedorId, ct))
            validacao.Errors.Add(new("fornecedorId", "Fornecedor não encontrado."));

        var insumoIds = itens.Select(i => i.InsumoId!.Value).ToList();
        var insumos = await banco.Insumos.Where(i => insumoIds.Contains(i.Id)).Select(i => i.Id).ToListAsync(ct);
        var embalagens = await banco.InsumoFornecedores.Where(v => v.FornecedorId == compra.FornecedorId && insumoIds.Contains(v.InsumoId))
            .ToDictionaryAsync(v => v.InsumoId, v => v.QuantidadePorEmbalagem, ct);
        var pedidoIds = itens.SelectMany(i => i.Pedidos ?? []).Where(p => p is not null).Select(p => p.PedidoId!.Value).Distinct().ToList();
        // Insumo só se compra para pedido com o sinal pago (RN13). A trava segura a situação até o fim da transação:
        // um cancelamento no meio espera, e um que chegou antes já não é achado.
        var ids = pedidoIds.ToArray();
        var aceitos = await banco.Database.SqlQuery<Guid>(
                $"SELECT id AS \"Value\" FROM pedido WHERE id = ANY ({ids}) AND status IN ('sinal_pago', 'em_producao') FOR SHARE")
            .ToListAsync(ct);

        var linhas = new List<object>();
        var vistos = new HashSet<Guid>();
        for (var i = 0; i < itens.Count; i++)
        {
            var insumo = itens[i].InsumoId!.Value;
            if (!insumos.Contains(insumo)) validacao.Errors.Add(new($"itens[{i}].insumoId", "Insumo não encontrado."));
            else if (!vistos.Add(insumo)) validacao.Errors.Add(new($"itens[{i}].insumoId", "Insumo repetido na compra."));

            var porEmbalagem = embalagens.GetValueOrDefault(insumo, 1m);
            var total = CompraItem.Total(itens[i].Embalagens!.Value, porEmbalagem);
            if (total <= 0 || total >= 1_000_000_000m) validacao.Errors.Add(new($"itens[{i}].embalagens", "A quantidade total ficou fora do limite."));
            var item = new CompraItem(compra.Id, insumo, itens[i].Embalagens!.Value, porEmbalagem, itens[i].PrecoTotal!.Value);
            linhas.Add(item);

            var pedidos = itens[i].Pedidos ?? [];
            var ligados = new HashSet<Guid>();
            for (var j = 0; j < pedidos.Count; j++)
            {
                var pedido = pedidos[j].PedidoId!.Value;
                var campo = $"itens[{i}].pedidos[{j}].pedidoId";
                if (!aceitos.Contains(pedido)) validacao.Errors.Add(new(campo, "Só pedido com sinal pago ou em produção."));
                else if (!ligados.Add(pedido)) validacao.Errors.Add(new(campo, "Pedido repetido no item."));
                else linhas.Add(new CompraItemPedido(item.Id, pedido, pedidos[j].Quantidade!.Value));
            }
        }
        return linhas;
    }

    internal static async Task<CompraResposta?> CarregarAsync(MaunzDbContext banco, Guid id, CancellationToken ct)
    {
        var compra = await banco.Compras.AsNoTracking().SingleOrDefaultAsync(c => c.Id == id, ct);
        if (compra is null) return null;

        // Fornecedor e insumo excluídos continuam legíveis nas compras antigas.
        var fornecedor = await banco.Fornecedores.IgnoreQueryFilters().Where(f => f.Id == compra.FornecedorId).Select(f => f.Nome).SingleAsync(ct);
        var itens = await (from i in banco.CompraItens
                           where i.CompraId == id
                           join n in banco.Insumos.IgnoreQueryFilters() on i.InsumoId equals n.Id
                           orderby n.Nome, n.Id
                           select new
                           {
                               Item = i,
                               n.Nome,
                               n.Unidade,
                               Recebido = banco.MovimentosEstoque.Where(m => m.CompraItemId == i.Id).Sum(m => m.Quantidade),
                           }).AsNoTracking().ToListAsync(ct);
        var pedidos = (await (from v in banco.CompraItemPedidos
                              join i in banco.CompraItens on v.CompraItemId equals i.Id
                              where i.CompraId == id
                              join p in banco.Pedidos on v.PedidoId equals p.Id
                              orderby p.Numero
                              select new { v.CompraItemId, v.PedidoId, p.Numero, v.Quantidade }).ToListAsync(ct))
            .ToLookup(v => v.CompraItemId, v => new PedidoAtendidoResposta(v.PedidoId, v.Numero, v.Quantidade));

        return new(compra.Id, compra.Numero, compra.FornecedorId, fornecedor, SituacaoDaCompra.Texto(compra.Status), compra.Previsao,
            compra.Observacao, compra.EnviadaEm, itens.Sum(x => x.Item.PrecoTotal), compra.Versao, compra.CriadoEm, compra.AtualizadoEm,
            itens.Select(x => new CompraItemResposta(x.Item.Id, x.Item.InsumoId, x.Nome, Insumos.TextoDaUnidade(x.Unidade), x.Item.Embalagens,
                x.Item.QuantidadePorEmbalagem, x.Item.QuantidadeTotal, x.Recebido, x.Item.PrecoTotal, pedidos[x.Item.Id].ToList())).ToList());
    }

    private static int? LerVersao(ValidationResult validacao, string? cabecalho, int? doCorpo)
    {
        var versao = CadastroComum.LerVersao(cabecalho) ?? doCorpo;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        return versao;
    }

    /// <summary>Falso quando alguém gravou a compra no meio.</summary>
    private static async Task<bool> SalvarAsync(MaunzDbContext banco, CancellationToken ct)
    {
        try
        {
            await banco.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
    }

    internal static IResult NaoEncontrada() => Results.Problem(title: "Compra não encontrada.", statusCode: StatusCodes.Status404NotFound);

    internal static IResult Recusada(string motivo) => Results.Problem(title: motivo, statusCode: StatusCodes.Status409Conflict);
}
