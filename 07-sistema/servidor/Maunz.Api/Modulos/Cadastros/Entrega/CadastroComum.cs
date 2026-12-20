using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>O que as rotas dos cadastros repetem igual: ler a versão do If-Match e excluir sem apagar.</summary>
public static class CadastroComum
{
    /// <summary>If-Match com a versão, com ou sem aspas ("3").</summary>
    public static int? LerVersao(string? cabecalho) =>
        int.TryParse(cabecalho?.Trim().Trim('"'), out var v) ? v : null;

    /// <summary>Exclusão lógica idempotente; se alguém editou no meio, recarrega e exclui a versão nova (duas tentativas).</summary>
    public static async Task<IResult> ExcluirAsync<T>(MaunzDbContext banco, DbSet<T> conjunto, Guid id, TimeProvider relogio, CancellationToken ct)
        where T : RegistroRastreado
    {
        for (var tentativa = 0; ; tentativa++)
        {
            var registro = await conjunto.SingleOrDefaultAsync(r => r.Id == id, ct);
            if (registro is null) return Results.NoContent(); // já excluído (ou nunca existiu): repetir é seguro
            registro.Excluir(null, relogio.GetUtcNow());
            try
            {
                await banco.SaveChangesAsync(ct);
                return Results.NoContent();
            }
            catch (DbUpdateConcurrencyException) when (tentativa == 0)
            {
                banco.ChangeTracker.Clear();
            }
        }
    }
}
