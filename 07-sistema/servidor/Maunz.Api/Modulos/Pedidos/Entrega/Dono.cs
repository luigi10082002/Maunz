using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Pedidos.Entrega;

/// <summary>
/// CA11: para quem não é papeleiro, pedido de outra pessoa (ou que não existe) responde 404, sem nenhum dado.
/// Vai depois do <see cref="UsuarioAtualFiltro"/>, nas rotas cujo <c>{id}</c> é o do pedido.
/// </summary>
public sealed class DonoDoPedidoFiltro(MaunzDbContext banco, UsuarioAtual atual) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate proximo)
    {
        if (!atual.Papeleiro && Id(contexto) is { } id
            && !await banco.Pedidos.AnyAsync(p => p.Id == id && p.ClienteId == atual.ClienteId, contexto.HttpContext.RequestAborted))
            return PedidoRotas.NaoEncontrado();
        return await proximo(contexto);
    }

    internal static Guid? Id(EndpointFilterInvocationContext contexto) =>
        Guid.TryParse(contexto.HttpContext.Request.RouteValues["id"] as string, out var id) ? id : null;
}

/// <summary>O mesmo, nas rotas cujo <c>{id}</c> é o da solicitação.</summary>
public sealed class DonoDaSolicitacaoFiltro(MaunzDbContext banco, UsuarioAtual atual) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate proximo)
    {
        if (!atual.Papeleiro && DonoDoPedidoFiltro.Id(contexto) is { } id
            && !await banco.Solicitacoes.AnyAsync(s => s.Id == id && banco.Pedidos.Any(p => p.Id == s.PedidoId && p.ClienteId == atual.ClienteId),
                contexto.HttpContext.RequestAborted))
            return Results.Problem(title: "Solicitação não encontrada.", statusCode: StatusCodes.Status404NotFound);
        return await proximo(contexto);
    }
}

internal static class LadoDaMudanca
{
    /// <summary>De que lado vem a mudança de situação (tabela 7.2).</summary>
    public static QuemMuda Lado(this UsuarioAtual atual) => atual.Papeleiro ? QuemMuda.Papeleiro : QuemMuda.Cliente;
}
