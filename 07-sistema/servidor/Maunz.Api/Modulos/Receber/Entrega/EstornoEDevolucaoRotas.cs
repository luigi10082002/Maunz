using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static Maunz.Api.Modulos.Pedidos.Entrega.PedidoFluxoRotas;
using static Maunz.Api.Modulos.Receber.Entrega.RecebimentoRotas;

namespace Maunz.Api.Modulos.Receber.Entrega;

/// <summary>
/// Correção de um recebimento errado e dinheiro devolvido ao cliente. Nada se apaga. Como no registro,
/// a linha do pedido é travada e tudo vai numa transação.
/// </summary>
public sealed class EstornoEDevolucaoRotas : IRotas
{
    private const string IndiceDaChave = "devolucao_chave_unica";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        rotas.MapPost("/api/v1/recebimentos/{id:guid}/estorno", Estornar)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Contas a receber")
            .WithName("EstornarRecebimento")
            .WithSummary("Estorna um recebimento registrado errado, com motivo. Repetir não grava de novo.")
            .Produces<RecebimentoRegistradoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        rotas.MapPost("/api/v1/pedidos/{id:guid}/devolucoes", Devolver)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Contas a receber")
            .WithName("RegistrarDevolucao")
            .WithSummary("Registra uma devolução. Exige o cabeçalho Idempotency-Key; repetir com os mesmos dados não grava de novo.")
            .Produces<DevolucaoRegistradaResposta>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> Estornar(Guid id, EstornoEntrada corpo, IValidator<EstornoEntrada> validador,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var pedidoId = await (from r in banco.Recebimentos
                              join c in banco.ContasReceber on r.ContaId equals c.Id
                              where r.Id == id
                              select (Guid?)c.PedidoId).SingleOrDefaultAsync(ct);
        if (pedidoId is null) return Results.Problem(title: "Recebimento não encontrado.", statusCode: StatusCodes.Status404NotFound);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var pedido = (await TravarAsync(banco, pedidoId.Value, ct))!;
        var recebimento = await banco.Recebimentos.SingleAsync(r => r.Id == id, ct);
        if (recebimento.EstornadoEm is not null)
            return Results.Ok(new RecebimentoRegistradoResposta(RecebimentoResposta.De(recebimento), await LerAsync(banco, pedido, ct)));
        // Depois da repetição: o que já foi estornado responde igual, mesmo sem motivo.
        var validacao = await validador.ValidateAsync(corpo, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var dinheiro = await DinheiroAsync(banco, pedido, ct);
        var saldo = Saldo.De(dinheiro.Saldo.Total, dinheiro.Saldo.Sinal, dinheiro.Recebimentos.Where(r => r.Id != id), dinheiro.Devolucoes);
        if (saldo.Liquido < 0) return Recusado("Parte deste dinheiro já foi devolvida: o estorno deixaria o pedido devendo ao contrário.");

        var agora = relogio.GetUtcNow();
        recebimento.Estornar(corpo.Motivo!.Trim(), usuario.Id, agora);
        banco.Add(new Auditoria(usuario.Id, "recebimento", recebimento.Id, AcaoAuditoria.Alterou, null, agora));
        // Em produção ou depois, o estorno fica registrado e a situação não muda (RN71).
        if (pedido.Status == StatusPedido.SinalPago && !saldo.SinalCoberto)
            await VoltarAguardandoSinalAsync(banco, pedido, usuario.Id, agora, ct);
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Ok(new RecebimentoRegistradoResposta(RecebimentoResposta.De(recebimento), await LerAsync(banco, pedido, ct)));
    }

    /// <summary>Limpa a entrega prevista e o vencimento do saldo, salvo a nova entrega aceita (RN71).</summary>
    private static async Task VoltarAguardandoSinalAsync(MaunzDbContext banco, Pedido pedido, Guid? usuarioId, DateTimeOffset agora, CancellationToken ct)
    {
        banco.Add(pedido.MudarSituacao(StatusPedido.AguardandoSinal, QuemMuda.Papeleiro, new(SinalCoberto: false), usuarioId, agora).Historico!);
        var entrega = await NovaEntregaAceitaAsync(banco, pedido.Id, ct);
        if (entrega is { } data) pedido.PreverEntrega(data);
        else pedido.LimparEntrega();
        var cobranca = await banco.ContasReceber.SingleOrDefaultAsync(c => c.PedidoId == pedido.Id && c.Tipo == TipoCobranca.Saldo && c.CanceladaEm == null, ct);
        cobranca?.Cobrar(cobranca.Valor, entrega, usuarioId, agora);
    }

    private static async Task<IResult> Devolver(Guid id, ValorDevolvidoEntrada corpo, [FromHeader(Name = "Idempotency-Key")] string? chave,
        IValidator<ValorDevolvidoEntrada> validador, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        chave = Normalizacao.TextoOuNulo(chave);
        if (chave is null || chave.Length > MaximoDaChave)
            validacao.Errors.Add(new("chaveIdempotencia", $"Envie o cabeçalho Idempotency-Key, com até {MaximoDaChave} letras."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        var forma = RecebimentoValidador.Forma(corpo.Forma)!.Value;
        var causa = DevolucaoValidador.Causa(corpo.Causa)!.Value;
        var valor = corpo.Valor!.Value;
        var custo = corpo.CustoRetido ?? 0m;
        var devolvidoEm = corpo.DevolvidoEm!.Value;
        var motivo = corpo.Motivo!.Trim();

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();

        // A repetição vem antes das regras, como no recebimento.
        if (await banco.Devolucoes.AsNoTracking().SingleOrDefaultAsync(d => d.ChaveIdempotencia == chave, ct) is { } gravada)
            return gravada.PedidoId == id && gravada.Valor == valor && gravada.Forma == forma && gravada.DevolvidoEm == devolvidoEm
                && gravada.Causa == causa && gravada.CustoRetido == custo && gravada.Motivo == motivo
                ? Devolvido(gravada, await LerAsync(banco, pedido, ct))
                : ChaveReusada();

        var agora = relogio.GetUtcNow();
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        if (devolvidoEm > papelaria.Hoje(agora)) return Campo("devolvidoEm", "A data da devolução não pode ser futura.");
        if (!await banco.FormasPagamento.AnyAsync(f => f.Forma == forma && f.Ativo, ct)) return Campo("forma", "Esta forma de pagamento está desativada.");
        if (causa != CausaDevolucao.Excedente && pedido.Status != StatusPedido.Cancelado)
            return Campo("causa", "Devolução por desistência só em pedido cancelado.");
        if (causa != CausaDevolucao.DesistenciaDepoisCompra && custo != 0)
            return Campo("custoRetido", "Só a desistência depois da compra retém custo.");

        var saldo = (await DinheiroAsync(banco, pedido, ct)).Saldo;
        if (valor > saldo.Liquido) return Campo("valor", "O valor passa do que o cliente pagou.");
        if (causa == CausaDevolucao.Excedente && valor > saldo.Excedente) return Campo("valor", "O valor passa do excedente.");
        if (valor + custo > saldo.Liquido) return Campo("custoRetido", "O custo retido e o valor passam do que o cliente pagou.");

        var devolucao = new Devolucao(id, valor, forma, devolvidoEm, causa, custo, motivo, chave!, usuario.Id, agora);
        banco.AddRange(devolucao, new Auditoria(usuario.Id, "devolucao", devolucao.Id, AcaoAuditoria.Criou, null, agora));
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
        return Devolvido(devolucao, await LerAsync(banco, pedido, ct));
    }

    private static IResult Devolvido(Devolucao devolucao, CobrancasDoPedidoResposta pedido) =>
        Results.Created($"/api/v1/pedidos/{pedido.PedidoId}/cobrancas", new DevolucaoRegistradaResposta(DevolucaoResposta.De(devolucao), pedido));
}
