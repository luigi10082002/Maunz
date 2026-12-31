using System.Security.Claims;
using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Compras.Entrega;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static Maunz.Api.Modulos.Pedidos.Entrega.PedidoFluxoRotas;

namespace Maunz.Api.Modulos.Receber.Entrega;

/// <summary>
/// Cobranças de um pedido e registro do recebimento. O registro trava a linha do pedido: recalcula a cobertura,
/// muda a situação, define as datas e grava o aviso na mesma transação.
/// </summary>
public sealed class RecebimentoRotas : IRotas
{
    public const int MaximoDaChave = 64;
    private const string IndiceDaChave = "recebimento_chave_unica";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/api/v1/pedidos/{id:guid}/cobrancas", Cobrancas)
            .RequireAuthorization("cliente_ou_papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Contas a receber")
            .WithName("CobrancasDoPedido")
            .WithSummary("Sinal, saldo e recebimentos do pedido. O cliente vê só os próprios.")
            .Produces<CobrancasDoPedidoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        rotas.MapPost("/api/v1/cobrancas/{id:guid}/recebimentos", Registrar)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Contas a receber")
            .WithName("RegistrarRecebimento")
            .WithSummary("Registra um pagamento. Exige o cabeçalho Idempotency-Key; repetir com os mesmos dados não grava de novo.")
            .Produces<RecebimentoRegistradoResposta>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> Cobrancas(Guid id, ClaimsPrincipal pessoa, MaunzDbContext banco, UsuarioAtual usuario, CancellationToken ct)
    {
        var equipe = pessoa.IsInRole(PapelAcesso.Papeleiro.Nome()) || pessoa.IsInRole(PapelAcesso.Financeiro.Nome());
        var pedido = await banco.Pedidos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        // CA11: o pedido de outra pessoa responde como o que não existe.
        if (pedido is null || (!equipe && pedido.ClienteId != usuario.ClienteId)) return PedidoRotas.NaoEncontrado();
        var resposta = await LerAsync(banco, pedido, ct);
        // A sugestão de devolução é só da equipe: antes das compras, o cliente criaria expectativa errada (RN100).
        return Results.Ok(equipe ? resposta : resposta with { DevolucaoSugerida = null });
    }

    private static async Task<IResult> Registrar(Guid id, RecebimentoEntrada corpo, [FromHeader(Name = "Idempotency-Key")] string? chave,
        IValidator<RecebimentoEntrada> validador, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        chave = Normalizacao.TextoOuNulo(chave);
        if (chave is null || chave.Length > MaximoDaChave)
            validacao.Errors.Add(new("chaveIdempotencia", $"Envie o cabeçalho Idempotency-Key, com até {MaximoDaChave} letras."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        var forma = RecebimentoValidador.Forma(corpo.Forma)!.Value;
        var valor = corpo.Valor!.Value;
        var parcelas = (short)(corpo.Parcelas ?? 1);
        var recebidoEm = corpo.RecebidoEm!.Value;

        var pedidoId = await banco.ContasReceber.Where(c => c.Id == id).Select(c => (Guid?)c.PedidoId).SingleOrDefaultAsync(ct);
        if (pedidoId is null) return CobrancaNaoEncontrada();

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var pedido = (await TravarAsync(banco, pedidoId.Value, ct))!;

        // A repetição vem antes das regras: o que já foi gravado continua respondendo igual, mesmo que o resto tenha mudado.
        if (await banco.Recebimentos.AsNoTracking().SingleOrDefaultAsync(r => r.ChaveIdempotencia == chave, ct) is { } gravado)
            return gravado.ContaId == id && gravado.Valor == valor && gravado.Forma == forma && gravado.Parcelas == parcelas && gravado.RecebidoEm == recebidoEm
                ? Registrado(gravado, await LerAsync(banco, pedido, ct))
                : ChaveReusada();

        var conta = await banco.ContasReceber.SingleAsync(c => c.Id == id, ct);
        if (conta.CanceladaEm is not null) return Recusado("A cobrança está cancelada.");

        var agora = relogio.GetUtcNow();
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        if (recebidoEm > papelaria.Hoje(agora)) return Campo("recebidoEm", "A data do recebimento não pode ser futura.");
        var aceita = await banco.FormasPagamento.AsNoTracking().SingleAsync(f => f.Forma == forma, ct);
        if (!aceita.Ativo) return Campo("forma", "Esta forma de pagamento está desativada.");
        if (parcelas > 1 && !FormaPagamento.Parcela(forma)) return Campo("parcelas", "Só o cartão de crédito aceita parcelas.");
        if (parcelas > aceita.MaximoParcelas) return Campo("parcelas", $"O máximo desta forma é {aceita.MaximoParcelas}.");
        // Todo dinheiro conta para o sinal (RN69): os termos valem para qualquer cobrança enquanto ele é aguardado.
        if (pedido.Status == StatusPedido.AguardandoSinal && pedido.TermosAceitosEm is null)
            return Campo("termos", "Falta o aceite das regras de cancelamento.");

        var dinheiro = await DinheiroAsync(banco, pedido, ct);
        var faltaNaCobranca = conta.Valor - dinheiro.Recebimentos.Where(r => r.ContaId == id && r.EstornadoEm is null).Sum(r => r.Valor);
        // Cobrança já coberta por outra (tudo pago de uma vez): qualquer valor pede confirmação.
        var esperado = Math.Max(0m, Math.Min(faltaNaCobranca, dinheiro.Saldo.APagar));
        if (valor != esperado && !corpo.ConfirmarDiferenca)
            return Campo("confirmarDiferenca", $"O valor é diferente do que falta nesta cobrança (R$ {esperado.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))}). Confirme para registrar.");

        var recebimento = new Recebimento(id, valor, forma, parcelas, recebidoEm, chave!, usuario.Id, agora);
        banco.AddRange(recebimento, new Auditoria(usuario.Id, "recebimento", recebimento.Id, AcaoAuditoria.Criou, null, agora));

        var aviso = "recebimento_registrado";
        List<Recebimento> todos = [.. dinheiro.Recebimentos, recebimento];
        var saldo = Saldo.De(dinheiro.Saldo.Total, dinheiro.Saldo.Sinal, todos, dinheiro.Devolucoes);
        if (pedido.Status == StatusPedido.AguardandoSinal && saldo.SinalCoberto)
        {
            await ConfirmarSinalAsync(banco, pedido, todos, usuario.Id, agora, ct);
            aviso = "sinal_pago";
        }
        await AvisarClienteAsync(banco, pedido, aviso, agora, ct);

        try
        {
            await banco.SaveChangesAsync(ct);
        }
        // A mesma chave em outro pedido não espera a mesma trava.
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceDaChave))
        {
            return ChaveReusada();
        }
        await transacao.CommitAsync(ct);
        return Registrado(recebimento, await LerAsync(banco, pedido, ct));
    }

    /// <summary>O sinal ficou coberto: o prazo começa (RN48) e o saldo passa a vencer na entrega (RN40).</summary>
    private static async Task ConfirmarSinalAsync(MaunzDbContext banco, Pedido pedido, IReadOnlyList<Recebimento> recebimentos,
        Guid? usuarioId, DateTimeOffset agora, CancellationToken ct)
    {
        // O lado é o da papelaria, mesmo quando quem registra é o financeiro.
        banco.Add(pedido.MudarSituacao(StatusPedido.SinalPago, QuemMuda.Papeleiro, new(SinalCoberto: true), usuarioId, agora).Historico!);
        // A nova entrega combinada numa solicitação prevalece (RN58), se não for anterior ao pagamento (RN97).
        var combinada = await NovaEntregaAceitaAsync(banco, pedido.Id, ct);
        var prazo = await banco.PedidoVersoes.Where(v => v.Id == pedido.VersaoVigenteId).Select(v => v.PrazoProducaoDias).SingleAsync(ct);
        // Em partes, o sinal se completa no pagamento mais recente.
        var pagoEm = recebimentos.Where(r => r.EstornadoEm is null).Max(r => r.RecebidoEm);
        var entrega = combinada is { } data && data >= pagoEm ? data : Pedido.EntregaAPartirDe(pagoEm, prazo!.Value);
        pedido.PreverEntrega(entrega);
        var saldo = await banco.ContasReceber.SingleOrDefaultAsync(c => c.PedidoId == pedido.Id && c.Tipo == TipoCobranca.Saldo && c.CanceladaEm == null, ct);
        saldo?.Cobrar(saldo.Valor, entrega, usuarioId, agora);
    }

    internal static Task<DateOnly?> NovaEntregaAceitaAsync(MaunzDbContext banco, Guid pedidoId, CancellationToken ct) =>
        banco.Solicitacoes
            .Where(s => s.PedidoId == pedidoId && s.Status == StatusSolicitacao.Aceita && s.NovaEntrega != null)
            .OrderByDescending(s => s.RespondidoEm).Select(s => s.NovaEntrega).FirstOrDefaultAsync(ct);

    internal sealed record Dinheiro(List<ContaReceber> Contas, List<Recebimento> Recebimentos, List<Devolucao> Devolucoes, Saldo Saldo);

    /// <summary>Tudo do pedido, também os recebimentos de cobranças canceladas (RN69).</summary>
    internal static async Task<Dinheiro> DinheiroAsync(MaunzDbContext banco, Pedido pedido, CancellationToken ct)
    {
        var contas = await banco.ContasReceber.AsNoTracking().Where(c => c.PedidoId == pedido.Id).OrderBy(c => c.Tipo).ToListAsync(ct);
        var ids = contas.Select(c => c.Id).ToList();
        var recebimentos = await banco.Recebimentos.AsNoTracking().Where(r => ids.Contains(r.ContaId))
            .OrderBy(r => r.CriadoEm).ThenBy(r => r.Id).ToListAsync(ct);
        var devolucoes = await banco.Devolucoes.AsNoTracking().Where(d => d.PedidoId == pedido.Id).ToListAsync(ct);
        var total = await banco.PedidoVersoes.Where(v => v.Id == pedido.VersaoVigenteId).Select(v => v.Total).SingleAsync(ct);
        var sinal = contas.Where(c => c.Tipo == TipoCobranca.Sinal && c.CanceladaEm == null).Sum(c => c.Valor);
        return new(contas, recebimentos, devolucoes, Saldo.De(total, sinal, recebimentos, devolucoes));
    }

    internal static async Task<CobrancasDoPedidoResposta> LerAsync(MaunzDbContext banco, Pedido pedido, CancellationToken ct)
    {
        var (contas, recebimentos, devolucoes, saldo) = await DinheiroAsync(banco, pedido, ct);
        var porConta = recebimentos.ToLookup(r => r.ContaId);
        var cancelado = pedido.Status == StatusPedido.Cancelado;
        // Sugestão (RN49): antes da compra, tudo; depois, menos o custo comprado. O papeleiro pode reter mais (trabalho feito),
        // e o que já foi retido numa devolução não é descontado de novo.
        decimal? sugerida = cancelado
            ? Math.Max(0m, saldo.Liquido - Math.Max(await ComprasDoPedido.CustoAsync(banco, pedido.Id, ct), devolucoes.Sum(d => d.CustoRetido)))
            : null;
        return new(pedido.Id, PedidoRotas.Texto(pedido.Status), saldo.Total, saldo.Sinal, saldo.Liquido,
            cancelado ? 0m : saldo.APagar, saldo.Excedente, pedido.EntregaPrevista,
            [.. contas.Select(c => new CobrancaResposta(c.Id, PedidoRotas.Texto(c.Tipo), c.Valor, c.Vencimento, c.CanceladaEm is not null,
                [.. porConta[c.Id].Select(RecebimentoResposta.De)]))],
            [.. devolucoes.OrderBy(d => d.CriadoEm).ThenBy(d => d.Id).Select(DevolucaoResposta.De)], sugerida);
    }

    private static IResult Registrado(Recebimento recebimento, CobrancasDoPedidoResposta pedido) =>
        Results.Created($"/api/v1/pedidos/{pedido.PedidoId}/cobrancas", new RecebimentoRegistradoResposta(RecebimentoResposta.De(recebimento), pedido));

    internal static IResult ChaveReusada() => Recusado("Esta chave de envio já foi usada com outros dados.");

    private static IResult CobrancaNaoEncontrada() => Results.Problem(title: "Cobrança não encontrada.", statusCode: StatusCodes.Status404NotFound);
}
