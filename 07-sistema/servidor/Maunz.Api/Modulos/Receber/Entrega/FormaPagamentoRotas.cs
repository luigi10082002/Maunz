using System.Text.Json;
using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Receber.Entrega;

/// <summary>Formas de pagamento: seis linhas fixas, que se leem e se editam. A versão é o <c>xmin</c> da linha.</summary>
public sealed class FormaPagamentoRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        // Fora do grupo: quem paga também precisa saber o que a papelaria aceita (o pagamento é fora do sistema).
        rotas.MapGet("/api/v1/formas-pagamento/aceitas", async (MaunzDbContext banco, CancellationToken ct) =>
                Results.Ok((await banco.FormasPagamento.AsNoTracking().Where(f => f.Ativo).OrderBy(f => f.Forma).ToListAsync(ct))
                    .Select(f => new FormaAceitaResposta(f.Nome, f.MaximoParcelas))))
            .RequireAuthorization("cliente_ou_papeleiro")
            .WithTags("Formas de pagamento")
            .WithName("FormasDePagamentoAceitas")
            .WithSummary("As formas de pagamento ativas, para o cliente.")
            .Produces<IReadOnlyList<FormaAceitaResposta>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        var grupo = rotas.MapGroup("/api/v1/formas-pagamento")
            .WithTags("Formas de pagamento")
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", async (MaunzDbContext banco, CancellationToken ct) =>
                Results.Ok((await banco.FormasPagamento.AsNoTracking().OrderBy(f => f.Forma).ToListAsync(ct)).Select(FormaPagamentoResposta.De)))
            .WithName("ListarFormasPagamento")
            .WithSummary("As formas de pagamento, ativas ou não.")
            .Produces<IReadOnlyList<FormaPagamentoResposta>>();

        grupo.MapPatch("/{forma}", Editar)
            .WithName("EditarFormaPagamento")
            .WithSummary("Liga ou desliga a forma e troca o máximo de parcelas. Exige a versão atual (cabeçalho If-Match ou campo versao).")
            .Produces<FormaPagamentoResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<IResult> Editar(string forma, FormaPagamentoEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<FormaPagamentoEntrada> validador, MaunzDbContext banco, UsuarioAtual atual, TimeProvider relogio, CancellationToken ct)
    {
        var escolhida = Enum.GetValues<FormaRecebimento>().Where(f => FormaPagamentoResposta.Texto(f) == forma).Cast<FormaRecebimento?>().FirstOrDefault();
        if (escolhida is not { } chave) return NaoEncontrada();

        var validacao = await validador.ValidateAsync(corpo, ct);
        var versao = uint.TryParse(seNaoMudou?.Trim().Trim('"'), out var v) ? v : corpo.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (corpo.MaximoParcelas > 1 && !FormaPagamento.Parcela(chave))
            validacao.Errors.Add(new("maximoParcelas", "Só o cartão de crédito aceita parcelas."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var registro = await banco.FormasPagamento.SingleOrDefaultAsync(f => f.Forma == chave, ct);
        if (registro is null) return NaoEncontrada();
        if (registro.Versao != versao!.Value) return Respostas.VersaoAntiga();

        registro.Atualizar(corpo.Ativo!.Value, (short)corpo.MaximoParcelas!.Value);
        var mudados = banco.Entry(registro).Properties.Where(p => p.IsModified).Select(p => p.Metadata.GetColumnName()).ToList();
        if (mudados.Count == 0) return Results.Ok(FormaPagamentoResposta.De(registro));
        // A chave da forma não é uuid: a auditoria usa o id vazio e diz qual foi nas alterações.
        banco.Add(new Auditoria(atual.Id, "forma_pagamento", Guid.Empty, AcaoAuditoria.Alterou, JsonSerializer.Serialize(new { forma, campos = mudados }), relogio.GetUtcNow()));
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        return Results.Ok(FormaPagamentoResposta.De(registro));
    }

    private static IResult NaoEncontrada() => Results.Problem(title: "Forma de pagamento não encontrada.", statusCode: StatusCodes.Status404NotFound);
}
