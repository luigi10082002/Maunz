using System.Data;
using System.Globalization;
using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Receber.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Maunz.Api.Modulos.Cadastros.Dominio;
using static Maunz.Api.Modulos.Pagar.Entrega.ContaPagarRotas;
using static Maunz.Api.Modulos.Pedidos.Entrega.PedidoFluxoRotas;

namespace Maunz.Api.Modulos.Pagar.Entrega;

/// <summary>
/// Caixa único (RN67), calculado na hora a partir das origens (RN92): nada é copiado para uma tabela de caixa.
/// SQL pelo EF, sem Dapper: a união é uma só e o EF já a filtra e soma.
/// </summary>
public sealed class CaixaRotas : IRotas
{
    private const int MaximoDeDias = 366;
    private const string IndiceDaChave = "lancamento_caixa_chave_unica", IndiceDoEstorno = "lancamento_caixa_estorno_unico";

    // Fica de fora o que foi estornado; no lançamento avulso, o original e o que o estorna.
    private const string Movimentos = """
        SELECT r.recebido_em AS "Data", 'recebimento' AS "Origem", r.id AS "Id", r.valor AS "Valor",
               'Pedido #' || p.numero AS "Descricao", r.forma::text AS "Forma", r.criado_em AS "CriadoEm"
          FROM recebimento r JOIN conta_receber c ON c.id = r.conta_id JOIN pedido p ON p.id = c.pedido_id
         WHERE r.estornado_em IS NULL
        UNION ALL
        SELECT d.devolvido_em, 'devolucao', d.id, -d.valor, 'Pedido #' || p.numero, d.forma::text, d.criado_em
          FROM devolucao d JOIN pedido p ON p.id = d.pedido_id
        UNION ALL
        SELECT g.pago_em, 'pagamento', g.id, -g.valor, c.descricao, g.forma::text, g.criado_em
          FROM pagamento g JOIN conta_pagar c ON c.id = g.conta_id
         WHERE g.estornado_em IS NULL
        UNION ALL
        SELECT l.data, 'lancamento', l.id, l.valor, l.descricao, NULL, l.criado_em
          FROM lancamento_caixa l
         WHERE l.estorna_id IS NULL AND NOT EXISTS (SELECT 1 FROM lancamento_caixa e WHERE e.estorna_id = l.id)
        """;

    private sealed class Movimento
    {
        public DateOnly Data { get; set; }
        public string Origem { get; set; } = "";
        public Guid Id { get; set; }
        public decimal Valor { get; set; }
        public string Descricao { get; set; } = "";
        public string? Forma { get; set; }
        public DateTimeOffset CriadoEm { get; set; }
    }

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        rotas.MapPost("/api/v1/caixa/lancamentos", Lancar)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Caixa")
            .WithName("LancarNoCaixa")
            .WithSummary("Saldo inicial, aporte, retirada ou estorno (estornaId) de um lançamento. Exige o cabeçalho Idempotency-Key; repetir com os mesmos dados não grava de novo.")
            .Produces<LancamentoCaixaResposta>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        rotas.MapGet("/api/v1/caixa", Consultar)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Caixa")
            .WithName("ConsultarCaixa")
            .WithSummary($"Caixa do período (de=AAAA-MM-DD&ate=AAAA-MM-DD, até {MaximoDeDias} dias): saldo anterior, movimentos e saldo final.")
            .Produces<CaixaResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        rotas.MapGet("/api/v1/caixa/fluxo", Fluxo)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Caixa")
            .WithName("ConsultarFluxoDeCaixa")
            .WithSummary($"Saldo de hoje e o previsto por dia até ate=AAAA-MM-DD (até {MaximoDeDias} dias), pelas cobranças e contas em aberto.")
            .Produces<FluxoDeCaixaResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);
    }

    private static async Task<IResult> Lancar(LancamentoCaixaEntrada corpo, [FromHeader(Name = "Idempotency-Key")] string? chave,
        IValidator<LancamentoCaixaEntrada> validador, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        chave = Normalizacao.TextoOuNulo(chave);
        if (chave is null || chave.Length > RecebimentoRotas.MaximoDaChave)
            validacao.Errors.Add(new("chaveIdempotencia", $"Envie o cabeçalho Idempotency-Key, com até {RecebimentoRotas.MaximoDaChave} letras."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        var descricao = corpo.Descricao!.Trim();

        // A repetição vem antes das regras, como no recebimento.
        if (await RepetidoAsync(banco, chave!, corpo, descricao, ct) is { } repetido) return repetido;

        DateOnly data;
        decimal valor;
        var categoria = corpo.CategoriaId;
        if (corpo.EstornaId is { } alvo)
        {
            var original = await banco.LancamentosCaixa.AsNoTracking().SingleOrDefaultAsync(l => l.Id == alvo, ct);
            if (original is null) return Campo("estornaId", "Lançamento não encontrado.");
            if (original.EstornaId is not null) return Campo("estornaId", "Um estorno não se estorna: lance de novo o valor.");
            if (await banco.LancamentosCaixa.AnyAsync(l => l.EstornaId == alvo, ct)) return JaEstornado();
            (data, valor, categoria) = (original.Data, -original.Valor, original.CategoriaId);
        }
        else
        {
            (data, valor) = (corpo.Data!.Value, corpo.Valor!.Value);
            if (data > await HojeAsync(banco, relogio, ct)) return Campo("data", "A data do lançamento não pode ser futura.");
            if (categoria is not null && !await banco.CategoriasDespesa.AnyAsync(c => c.Id == categoria && c.Ativo, ct))
                return Campo("categoriaId", "Categoria não encontrada ou desativada.");
        }

        var agora = relogio.GetUtcNow();
        var lancamento = new LancamentoCaixa(data, valor, descricao, categoria, corpo.EstornaId, chave!, usuario.Id, agora);
        banco.AddRange(lancamento, new Auditoria(usuario.Id, "lancamento_caixa", lancamento.Id, AcaoAuditoria.Criou, null, agora));
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        // Dois envios ao mesmo tempo: os índices únicos deixam passar um só.
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceDaChave) || Respostas.ViolouIndice(erro, IndiceDoEstorno))
        {
            return await RepetidoAsync(banco, chave!, corpo, descricao, ct) ?? JaEstornado();
        }
        return Lancado(lancamento);
    }

    private static async Task<IResult?> RepetidoAsync(MaunzDbContext banco, string chave, LancamentoCaixaEntrada corpo, string descricao,
        CancellationToken ct)
    {
        var gravado = await banco.LancamentosCaixa.AsNoTracking().SingleOrDefaultAsync(l => l.ChaveIdempotencia == chave, ct);
        if (gravado is null) return null;
        var igual = gravado.Descricao == descricao && gravado.EstornaId == corpo.EstornaId
            && (corpo.EstornaId is not null || (gravado.Data == corpo.Data && gravado.Valor == corpo.Valor && gravado.CategoriaId == corpo.CategoriaId));
        return igual ? Lancado(gravado) : RecebimentoRotas.ChaveReusada();
    }

    private static IResult Lancado(LancamentoCaixa l) => Results.Created("/api/v1/caixa/lancamentos", LancamentoCaixaResposta.De(l));

    private static IResult JaEstornado() => Recusada("Este lançamento já foi estornado.");

    private static async Task<IResult> Consultar(MaunzDbContext banco, CancellationToken ct, string? de = null, string? ate = null)
    {
        if (LerData(de) is not { } inicio) return Campo("de", "Informe a data como AAAA-MM-DD.");
        if (LerData(ate) is not { } fim) return Campo("ate", "Informe a data como AAAA-MM-DD.");
        if (fim < inicio) return Campo("ate", "O fim é antes do começo.");
        if (fim.DayNumber - inicio.DayNumber >= MaximoDeDias) return Campo("ate", $"O período passa de {MaximoDeDias} dias.");

        // O saldo anterior e as linhas têm de ver o mesmo banco.
        await using var transacao = await banco.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var anterior = await Todos(banco).Where(m => m.Data < inicio).SumAsync(m => m.Valor, ct);
        var linhas = await Todos(banco).Where(m => m.Data >= inicio && m.Data <= fim)
            .OrderBy(m => m.Data).ThenBy(m => m.CriadoEm).ThenBy(m => m.Id).ToListAsync(ct);

        var entradas = linhas.Where(m => m.Origem == "recebimento").Sum(m => m.Valor);
        var saidas = -linhas.Where(m => m.Origem is "devolucao" or "pagamento").Sum(m => m.Valor);
        var avulsos = linhas.Where(m => m.Origem == "lancamento").Sum(m => m.Valor);
        return Results.Ok(new CaixaResposta(inicio, fim, anterior, entradas, saidas, avulsos, anterior + entradas - saidas + avulsos,
            [.. linhas.Select(m => new MovimentoCaixaResposta(m.Data, m.Origem, m.Id, m.Valor, m.Descricao, m.Forma))]));
    }

    private static async Task<IResult> Fluxo(MaunzDbContext banco, TimeProvider relogio, CancellationToken ct, string? ate = null)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var hoje = await HojeAsync(banco, relogio, ct);
        if (LerData(ate) is not { } fim) return Campo("ate", "Informe a data como AAAA-MM-DD.");
        if (fim < hoje) return Campo("ate", "Use hoje ou uma data futura.");
        if (fim.DayNumber - hoje.DayNumber >= MaximoDeDias) return Campo("ate", $"O período passa de {MaximoDeDias} dias.");

        var atual = await Todos(banco).Where(m => m.Data <= hoje).SumAsync(m => m.Valor, ct);
        var cobrancas = await CobrancaListaRotas.Consulta(banco)
            .Where(l => l.Conta.CanceladaEm == null && l.Liquido < l.Alvo && (l.Conta.Vencimento == null || l.Conta.Vencimento <= fim))
            .ToListAsync(ct);
        var contas = await banco.ContasPagar.AsNoTracking().Where(c => c.CanceladaEm == null && c.Vencimento <= fim)
            .Select(c => new
            {
                c.Vencimento,
                Aberto = c.Valor - banco.Pagamentos.Where(p => p.ContaId == c.Id && p.EstornadoEm == null).Sum(p => p.Valor),
            })
            .Where(c => c.Aberto > 0)
            .ToListAsync(ct);

        DateOnly Dia(DateOnly vencimento) => vencimento < hoje ? hoje : vencimento;
        var previstos = cobrancas.Where(l => l.Conta.Vencimento is not null)
            .Select(l => (Data: Dia(l.Conta.Vencimento!.Value), Receber: CobrancaListaRotas.Falta(l), Pagar: 0m))
            .Concat(contas.Select(c => (Data: Dia(c.Vencimento), Receber: 0m, Pagar: c.Aberto)));
        var saldo = atual;
        List<DiaDoFluxoResposta> dias = [];
        foreach (var dia in previstos.GroupBy(p => p.Data).OrderBy(g => g.Key))
        {
            var (receber, pagar) = (dia.Sum(p => p.Receber), dia.Sum(p => p.Pagar));
            saldo += receber - pagar;
            dias.Add(new(dia.Key, receber, pagar, saldo));
        }
        var semVencimento = cobrancas.Where(l => l.Conta.Vencimento is null).Sum(CobrancaListaRotas.Falta);
        return Results.Ok(new FluxoDeCaixaResposta(hoje, fim, atual, semVencimento, saldo, dias));
    }

    private static IQueryable<Movimento> Todos(MaunzDbContext banco) => banco.Database.SqlQueryRaw<Movimento>(Movimentos);

    private static DateOnly? LerData(string? texto) =>
        DateOnly.TryParseExact(texto?.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data) ? data : null;
}
