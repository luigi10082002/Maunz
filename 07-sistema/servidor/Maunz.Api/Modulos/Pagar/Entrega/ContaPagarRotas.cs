using System.ComponentModel;
using FluentValidation;
using FluentValidation.Results;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pagar.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Pagar.Entrega;

/// <summary>Contas a pagar e despesas. Editar e cancelar só sem pagamento ativo (o estorno de todos libera de novo), com a linha travada.</summary>
public sealed class ContaPagarRotas : IRotas
{
    private static readonly string[] Situacoes = ["aberta", "parcial", "paga", "cancelada", "vencida"];

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/contas-pagar")
            .WithTags("Contas a pagar")
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", Listar)
            .WithName("ListarContasAPagar")
            .WithSummary("Contas por vencimento. Filtros: situacao (aberta inclui a parcial; vencida é atalho, ver o parâmetro), de e ate (vencimento) e fornecedorId.")
            .Produces<ListaPaginada<ContaPagarResposta>>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapPost("/", Criar)
            .WithName("CriarContaAPagar")
            .WithSummary("Lança uma despesa. Com parcelas, divide o valor (centavos na última) com vencimentos mensais; devolve as contas criadas.")
            .Produces<IReadOnlyList<ContaPagarResposta>>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapPatch("/{id:guid}", Editar)
            .WithName("EditarContaAPagar")
            .WithSummary("Troca os dados de uma conta sem pagamento. Exige a versão atual (cabeçalho If-Match ou campo versao).")
            .Produces<ContaPagarResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapPost("/{id:guid}/cancelamento", Cancelar)
            .WithName("CancelarContaAPagar")
            .WithSummary("Cancela uma conta sem pagamento. Exige a versão atual. Repetir devolve 200.")
            .Produces<ContaPagarResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> Listar(MaunzDbContext banco, TimeProvider relogio, CancellationToken ct,
        [Description("aberta (inclui a parcial), parcial, paga ou cancelada. vencida é atalho para aberta ou parcial com vencimento antes de hoje, no fuso da papelaria.")]
        string? situacao = null,
        DateOnly? de = null, DateOnly? ate = null, Guid? fornecedorId = null, int? pagina = null, int? tamanho = null)
    {
        situacao = Normalizacao.TextoOuNulo(situacao);
        if (situacao is not null && !Situacoes.Contains(situacao))
            return Respostas.Invalido(new([new ValidationFailure("situacao", "Situação desconhecida.")]));

        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        var hoje = await HojeAsync(banco, relogio, ct);
        var consulta = banco.ContasPagar.AsNoTracking();
        if (de is { } inicio) consulta = consulta.Where(c => c.Vencimento >= inicio);
        if (ate is { } fim) consulta = consulta.Where(c => c.Vencimento <= fim);
        if (fornecedorId is { } fornecedor) consulta = consulta.Where(c => c.FornecedorId == fornecedor);

        var comPago = ComPago(banco, consulta);
        comPago = situacao switch
        {
            "aberta" => EmAberto(comPago),
            "parcial" => comPago.Where(x => x.Conta.CanceladaEm == null && x.Pago > 0 && x.Pago < x.Conta.Valor),
            "paga" => comPago.Where(x => x.Conta.CanceladaEm == null && x.Pago >= x.Conta.Valor),
            "cancelada" => comPago.Where(x => x.Conta.CanceladaEm != null),
            "vencida" => EmAberto(comPago).Where(x => x.Conta.Vencimento < hoje),
            _ => comPago,
        };

        var total = await comPago.CountAsync(ct);
        var ids = await comPago.OrderBy(x => x.Conta.Vencimento).ThenBy(x => x.Conta.Id)
            .Skip((numero - 1) * itensPorPagina).Take(itensPorPagina).Select(x => x.Conta.Id).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<ContaPagarResposta>(await CarregarAsync(banco, ids, hoje, ct), total, numero, itensPorPagina));
    }

    internal sealed class ContaComPago
    {
        public required ContaPagar Conta { get; init; }
        public decimal Pago { get; init; }
    }

    internal static IQueryable<ContaComPago> ComPago(MaunzDbContext banco, IQueryable<ContaPagar> contas) =>
        contas.Select(c => new ContaComPago
        {
            Conta = c,
            Pago = banco.Pagamentos.Where(p => p.ContaId == c.Id && p.EstornadoEm == null).Sum(p => p.Valor),
        });

    /// <summary>Não cancelada e ainda não quitada, o que inclui a parcial (também usada no caixa e no painel).</summary>
    internal static IQueryable<ContaComPago> EmAberto(IQueryable<ContaComPago> contas) =>
        contas.Where(x => x.Conta.CanceladaEm == null && x.Pago < x.Conta.Valor);

    private static async Task<IResult> Criar(ContaPagarEntrada corpo, IValidator<ContaPagarEntrada> validador, MaunzDbContext banco,
        TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        var parcelas = corpo.Parcelas ?? 1;
        if (corpo.Valor < parcelas * 0.01m) validacao.Errors.Add(new("parcelas", "O valor não dá um centavo por parcela."));
        await ConferirReferenciasAsync(banco, corpo, null, validacao, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var agora = relogio.GetUtcNow();
        var contas = ContaPagar.Dividir(corpo.Valor!.Value, parcelas)
            .Select((valor, i) => new ContaPagar(corpo.FornecedorId, null, corpo.CategoriaId!.Value, corpo.Descricao!.Trim(), (short)(i + 1),
                (short)parcelas, valor, corpo.Vencimento!.Value.AddMonths(i), agora))
            .ToList();
        banco.AddRange(contas);
        await banco.SaveChangesAsync(ct);
        var criadas = await CarregarAsync(banco, contas.Select(c => c.Id).ToList(), await HojeAsync(banco, relogio, ct), ct);
        return Results.Created("/api/v1/contas-pagar", criadas);
    }

    private static async Task<IResult> Editar(Guid id, ContaPagarEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<ContaPagarEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var conta = await TravarAsync(banco, id, ct);
        if (conta is null) return NaoEncontrada();
        if (conta.Versao != versao) return Respostas.VersaoAntiga();
        if (conta.CanceladaEm is not null) return Recusada("A conta está cancelada.");
        if (await TemPagamentoAsync(banco, id, ct)) return Recusada("A conta já tem pagamento; estorne antes de mudar.");
        await ConferirReferenciasAsync(banco, corpo, conta, validacao, ct);
        if (conta.CompraId is not null && corpo.FornecedorId != conta.FornecedorId)
            validacao.Errors.Add(new("fornecedorId", "O fornecedor é o da compra."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        conta.Atualizar(corpo.FornecedorId, corpo.CategoriaId!.Value, corpo.Descricao!.Trim(), corpo.Valor!.Value, corpo.Vencimento!.Value,
            relogio.GetUtcNow());
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return await RespostaAsync(banco, id, relogio, ct);
    }

    private static async Task<IResult> Cancelar(Guid id, ContaPagarCancelamentoEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        if (versao is null) return Respostas.Invalido(new([new ValidationFailure("versao", "Informe a versão atual (If-Match ou campo versao).")]));

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var conta = await TravarAsync(banco, id, ct);
        if (conta is null) return NaoEncontrada();
        // Já cancelada: devolve como está, sem gravar nada.
        if (conta.CanceladaEm is not null) return await RespostaAsync(banco, id, relogio, ct);
        if (conta.Versao != versao) return Respostas.VersaoAntiga();
        if (await TemPagamentoAsync(banco, id, ct)) return Recusada("A conta já tem pagamento; estorne antes de cancelar.");

        conta.Cancelar(relogio.GetUtcNow());
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return await RespostaAsync(banco, id, relogio, ct);
    }

    internal static async Task<ContaPagar?> TravarAsync(MaunzDbContext banco, Guid id, CancellationToken ct)
    {
        await banco.Database.ExecuteSqlAsync($"SELECT 1 FROM conta_pagar WHERE id = {id} FOR UPDATE", ct);
        return await banco.ContasPagar.SingleOrDefaultAsync(c => c.Id == id, ct);
    }

    private static Task<bool> TemPagamentoAsync(MaunzDbContext banco, Guid id, CancellationToken ct) =>
        banco.Pagamentos.AnyAsync(p => p.ContaId == id && p.EstornadoEm == null, ct);

    /// <summary>Categoria ativa e fornecedor não excluído; na edição, o que já estava na conta continua valendo.</summary>
    private static async Task ConferirReferenciasAsync(MaunzDbContext banco, ContaPagarEntrada corpo, ContaPagar? atual,
        ValidationResult validacao, CancellationToken ct)
    {
        if (corpo.CategoriaId != atual?.CategoriaId && !await banco.CategoriasDespesa.AnyAsync(c => c.Id == corpo.CategoriaId && c.Ativo, ct))
            validacao.Errors.Add(new("categoriaId", "Categoria não encontrada ou desativada."));
        if (corpo.FornecedorId is { } fornecedor && fornecedor != atual?.FornecedorId
            && !await banco.Fornecedores.AnyAsync(f => f.Id == fornecedor, ct))
            validacao.Errors.Add(new("fornecedorId", "Fornecedor não encontrado."));
    }

    internal static async Task<DateOnly> HojeAsync(MaunzDbContext banco, TimeProvider relogio, CancellationToken ct) =>
        (await banco.Papelarias.AsNoTracking().SingleAsync(ct)).Hoje(relogio.GetUtcNow());

    private static async Task<IResult> RespostaAsync(MaunzDbContext banco, Guid id, TimeProvider relogio, CancellationToken ct) =>
        Results.Ok((await CarregarAsync(banco, [id], await HojeAsync(banco, relogio, ct), ct))[0]);

    /// <summary>As contas pedidas, por vencimento. Fornecedor excluído continua legível.</summary>
    internal static async Task<List<ContaPagarResposta>> CarregarAsync(MaunzDbContext banco, List<Guid> ids, DateOnly hoje, CancellationToken ct)
    {
        var linhas = await banco.ContasPagar.AsNoTracking().Where(c => ids.Contains(c.Id))
            .OrderBy(c => c.Vencimento).ThenBy(c => c.Id)
            .Select(c => new
            {
                Conta = c,
                Fornecedor = banco.Fornecedores.IgnoreQueryFilters().Where(f => f.Id == c.FornecedorId).Select(f => f.Nome).FirstOrDefault(),
                Categoria = banco.CategoriasDespesa.Where(k => k.Id == c.CategoriaId).Select(k => k.Nome).First(),
                Pago = banco.Pagamentos.Where(p => p.ContaId == c.Id && p.EstornadoEm == null).Sum(p => p.Valor),
            }).ToListAsync(ct);
        var pagamentos = (await banco.Pagamentos.AsNoTracking().Where(p => ids.Contains(p.ContaId))
            .OrderBy(p => p.CriadoEm).ThenBy(p => p.Id).ToListAsync(ct)).ToLookup(p => p.ContaId);
        return linhas.Select(x =>
        {
            var c = x.Conta;
            var situacao = c.CanceladaEm is not null ? "cancelada" : x.Pago >= c.Valor ? "paga" : x.Pago > 0 ? "parcial" : "aberta";
            return new ContaPagarResposta(c.Id, c.FornecedorId, x.Fornecedor, c.CompraId, c.CategoriaId, x.Categoria, c.Descricao, c.Parcela,
                c.TotalParcelas, c.Valor, x.Pago, c.Vencimento, situacao, situacao is "aberta" or "parcial" && c.Vencimento < hoje,
                c.CanceladaEm, c.Versao, [.. pagamentos[c.Id].Select(PagamentoResposta.De)]);
        }).ToList();
    }

    internal static IResult NaoEncontrada() => Results.Problem(title: "Conta não encontrada.", statusCode: StatusCodes.Status404NotFound);

    internal static IResult Recusada(string motivo) => Results.Problem(title: motivo, statusCode: StatusCodes.Status409Conflict);
}
