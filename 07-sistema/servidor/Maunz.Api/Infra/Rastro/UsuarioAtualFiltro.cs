using Maunz.Api.Modulos.Usuarios.Aplicacao;

namespace Maunz.Api.Infra.Rastro;

/// <summary>Filtro das rotas que gravam: cria o usuário no primeiro acesso e guarda o id para o rastro.</summary>
public sealed class UsuarioAtualFiltro(ProvisionadorDeUsuario provisionador, UsuarioAtual atual) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate proximo)
    {
        var http = contexto.HttpContext;
        atual.Id = (await provisionador.ObterOuCriarAsync(http.User, http.RequestAborted)).Id;
        return await proximo(contexto);
    }
}
