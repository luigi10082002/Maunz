using Maunz.Api.Infra;
using Maunz.Api.Modulos.Cadastros.Aplicacao;
using Maunz.Api.Modulos.Usuarios.Aplicacao;
using Maunz.Api.Modulos.Usuarios.Dominio;

namespace Maunz.Api.Modulos.Usuarios.Entrega;

public sealed record EuResposta(Guid Id, string Nome, string Email, string[] Papeis);

public sealed class EuRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        rotas.MapGet("/api/v1/eu", async (HttpContext http, ProvisionadorDeUsuario provisionador, ContaDoCliente conta, CancellationToken ct) =>
            {
                var usuario = await provisionador.ObterOuCriarAsync(http.User, ct);
                await conta.DaPessoaAsync(http.User, usuario, ct); // liga o cadastro do cliente já na entrada
                var papeis = usuario.Papeis.Select(p => p.Papel.Nome()).Order().ToArray();
                return Results.Ok(new EuResposta(usuario.Id, usuario.Nome, usuario.Email, papeis));
            })
            .WithName("ObterEu")
            .WithSummary("Pessoa autenticada: cria o usuário no primeiro acesso e devolve nome, e-mail e papéis.")
            .Produces<EuResposta>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
