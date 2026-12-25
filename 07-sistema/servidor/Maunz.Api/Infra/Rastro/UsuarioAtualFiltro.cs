using Maunz.Api.Modulos.Cadastros.Aplicacao;
using Maunz.Api.Modulos.Usuarios.Aplicacao;
using Maunz.Api.Modulos.Usuarios.Dominio;

namespace Maunz.Api.Infra.Rastro;

/// <summary>Filtro das rotas que gravam: cria o usuário no primeiro acesso e guarda quem é, para o rastro e o dono.</summary>
public sealed class UsuarioAtualFiltro(ProvisionadorDeUsuario provisionador, ContaDoCliente conta, UsuarioAtual atual) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext contexto, EndpointFilterDelegate proximo)
    {
        var http = contexto.HttpContext;
        var usuario = await provisionador.ObterOuCriarAsync(http.User, http.RequestAborted);
        atual.Id = usuario.Id;
        atual.Papeleiro = http.User.IsInRole(PapelAcesso.Papeleiro.Nome());
        atual.ClienteId = await conta.DaPessoaAsync(http.User, usuario, http.RequestAborted);
        return await proximo(contexto);
    }
}
