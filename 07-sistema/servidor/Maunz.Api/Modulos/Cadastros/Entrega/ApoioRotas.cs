using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

public sealed record FonteResposta(Guid Id, string Nome, string Url)
{
    /// <summary>Onde o site guarda o arquivo da fonte, o mesmo que o servidor leva em Fontes/.</summary>
    public const string Pasta = "/fontes/capa/";
}

/// <summary>Lista de fontes para as telas do papeleiro. Só leitura: o cadastro depende do envio de arquivo.</summary>
public sealed class ApoioRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1")
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/fontes", async (MaunzDbContext banco, CancellationToken ct) =>
                await banco.Fontes.AsNoTracking().OrderBy(f => f.Nome)
                    .Select(f => new FonteResposta(f.Id, f.Nome, FonteResposta.Pasta + f.Arquivo)).ToListAsync(ct))
            .WithTags("Modelos")
            .WithName("ListarFontes")
            .WithSummary("Todas as fontes de texto, em ordem de nome.");
    }
}
