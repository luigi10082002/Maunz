using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pagar.Dominio;
using Maunz.Api.Modulos.Receber.Entrega;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static Maunz.Api.Modulos.Pagar.Entrega.ContaPagarRotas;
using static Maunz.Api.Modulos.Pedidos.Entrega.PedidoFluxoRotas;

namespace Maunz.Api.Modulos.Pagar.Entrega;

/// <summary>
/// Pagamento de uma conta e estorno do pagamento errado (RN91). Nada se apaga. A linha da conta é travada:
/// dois pagamentos ao mesmo tempo não passam do que está em aberto.
/// </summary>
public sealed class PagamentoRotas : IRotas
{
    private const string IndiceDaChave = "pagamento_chave_unica";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        rotas.MapPost("/api/v1/contas-pagar/{id:guid}/pagamentos", Registrar)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Contas a pagar")
            .WithName("RegistrarPagamento")
            .WithSummary("Registra um pagamento, total ou parcial. Exige o cabeçalho Idempotency-Key; repetir com os mesmos dados não grava de novo.")
            .Produces<PagamentoRegistradoResposta>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        rotas.MapPost("/api/v1/pagamentos/{id:guid}/estorno", Estornar)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Contas a pagar")
            .WithName("EstornarPagamento")
            .WithSummary("Estorna um pagamento registrado errado, com motivo. A conta volta a ficar em aberto. Repetir não grava de novo.")
            .Produces<PagamentoRegistradoResposta>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> Registrar(Guid id, PagamentoEntrada corpo, [FromHeader(Name = "Idempotency-Key")] string? chave,
        [FromHeader(Name = "If-Match")] string? seNaoMudou, IValidator<PagamentoEntrada> validador, MaunzDbContext banco,
        UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        chave = Normalizacao.TextoOuNulo(chave);
        if (chave is null || chave.Length > RecebimentoRotas.MaximoDaChave)
            validacao.Errors.Add(new("chaveIdempotencia", $"Envie o cabeçalho Idempotency-Key, com até {RecebimentoRotas.MaximoDaChave} letras."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        var forma = RecebimentoValidador.Forma(corpo.Forma)!.Value;
        var valor = corpo.Valor!.Value;
        var pagoEm = corpo.PagoEm!.Value;

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var conta = await ContaPagarRotas.TravarAsync(banco, id, ct);
        if (conta is null) return NaoEncontrada();

        // A repetição vem antes das regras, como no recebimento.
        if (await banco.Pagamentos.AsNoTracking().SingleOrDefaultAsync(p => p.ChaveIdempotencia == chave, ct) is { } gravado)
            return gravado.ContaId == id && gravado.Valor == valor && gravado.Forma == forma && gravado.PagoEm == pagoEm
                ? Registrado(await RespostaAsync(banco, gravado, relogio, ct))
                : RecebimentoRotas.ChaveReusada();

        if (conta.CanceladaEm is not null) return Recusada("A conta está cancelada.");
        if ((CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao) is { } versao && conta.Versao != versao) return Respostas.VersaoAntiga();

        var agora = relogio.GetUtcNow();
        if (pagoEm > await HojeAsync(banco, relogio, ct)) return Campo("pagoEm", "A data do pagamento não pode ser futura.");
        if (!await banco.FormasPagamento.AnyAsync(f => f.Forma == forma && f.Ativo, ct)) return Campo("forma", "Esta forma de pagamento está desativada.");
        var pago = await banco.Pagamentos.Where(p => p.ContaId == id && p.EstornadoEm == null).SumAsync(p => p.Valor, ct);
        if (valor > conta.Valor - pago) return Campo("valor", "O valor passa do que está em aberto nesta conta.");

        var pagamento = new Pagamento(id, valor, forma, pagoEm, chave!, usuario.Id, agora);
        banco.AddRange(pagamento, new Auditoria(usuario.Id, "pagamento", pagamento.Id, AcaoAuditoria.Criou, null, agora));
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        // A mesma chave em outra conta não espera a mesma trava.
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, IndiceDaChave))
        {
            return RecebimentoRotas.ChaveReusada();
        }
        await transacao.CommitAsync(ct);
        return Registrado(await RespostaAsync(banco, pagamento, relogio, ct));
    }

    private static async Task<IResult> Estornar(Guid id, EstornoEntrada corpo, IValidator<EstornoEntrada> validador,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var contaId = await banco.Pagamentos.Where(p => p.Id == id).Select(p => (Guid?)p.ContaId).SingleOrDefaultAsync(ct);
        if (contaId is null) return Results.Problem(title: "Pagamento não encontrado.", statusCode: StatusCodes.Status404NotFound);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        await ContaPagarRotas.TravarAsync(banco, contaId.Value, ct);
        var pagamento = await banco.Pagamentos.SingleAsync(p => p.Id == id, ct);
        if (pagamento.EstornadoEm is not null) return Results.Ok(await RespostaAsync(banco, pagamento, relogio, ct));
        var validacao = await validador.ValidateAsync(corpo, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var agora = relogio.GetUtcNow();
        pagamento.Estornar(corpo.Motivo!.Trim(), usuario.Id, agora);
        banco.Add(new Auditoria(usuario.Id, "pagamento", pagamento.Id, AcaoAuditoria.Alterou, null, agora));
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Ok(await RespostaAsync(banco, pagamento, relogio, ct));
    }

    private static async Task<PagamentoRegistradoResposta> RespostaAsync(MaunzDbContext banco, Pagamento pagamento, TimeProvider relogio,
        CancellationToken ct) =>
        new(PagamentoResposta.De(pagamento), (await CarregarAsync(banco, [pagamento.ContaId], await HojeAsync(banco, relogio, ct), ct))[0]);

    private static IResult Registrado(PagamentoRegistradoResposta resposta) =>
        Results.Created($"/api/v1/contas-pagar/{resposta.Conta.Id}/pagamentos", resposta);
}
