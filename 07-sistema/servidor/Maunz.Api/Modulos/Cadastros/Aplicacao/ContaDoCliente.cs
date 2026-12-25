using System.Security.Claims;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Aplicacao;

/// <summary>
/// Liga a conta de quem tem o papel cliente (e nenhum papel da equipe) ao cadastro dele, no primeiro acesso.
/// Só com o e-mail confirmado no Keycloak (RN52): liga ao cadastro ativo de mesmo e-mail feito pela papelaria
/// (CA45) ou cria um. Sem confirmação nada é ligado nem criado.
/// </summary>
public sealed class ContaDoCliente(MaunzDbContext banco, UsuarioAtual atual, TimeProvider relogio)
{
    /// <summary>O cadastro de cliente de quem chama; nulo para a equipe e para quem não tem o papel cliente.</summary>
    public async Task<Guid?> DaPessoaAsync(ClaimsPrincipal pessoa, Usuario usuario, CancellationToken ct)
    {
        var daEquipe = Enum.GetValues<PapelAcesso>().Any(p => p != PapelAcesso.Cliente && pessoa.IsInRole(p.Nome()));
        if (daEquipe || !pessoa.IsInRole(PapelAcesso.Cliente.Nome())) return null;

        var emailConfirmado = string.Equals(pessoa.FindFirstValue("email_verified"), "true", StringComparison.OrdinalIgnoreCase);
        atual.Id = usuario.Id; // quem aparece no rastro
        try
        {
            return await LigarAsync(usuario, emailConfirmado, ct);
        }
        catch (DbUpdateException)
        {
            // Duas primeiras chamadas ao mesmo tempo: a outra gravou. Tenta de novo, agora só lendo.
            banco.ChangeTracker.Clear();
            return await LigarAsync(usuario, emailConfirmado, ct);
        }
    }

    private async Task<Guid?> LigarAsync(Usuario usuario, bool emailConfirmado, CancellationToken ct)
    {
        // O cadastro excluído continua sendo da conta: os pedidos dele não somem, e a conta não ganha outro.
        var ligado = await banco.Clientes.IgnoreQueryFilters().Where(c => c.UsuarioId == usuario.Id).Select(c => (Guid?)c.Id).SingleOrDefaultAsync(ct);
        if (ligado is not null || !emailConfirmado) return ligado;

        var agora = relogio.GetUtcNow();
        var email = usuario.Email.ToLowerInvariant();
        var cliente = await banco.Clientes.SingleOrDefaultAsync(c => c.Email != null && c.Email.ToLower() == email, ct);
        if (cliente is null)
        {
            cliente = new Cliente(usuario.Nome, usuario.Email, null, null, null, usuario.Id, agora);
            banco.Add(cliente);
        }
        else if (cliente.UsuarioId is not null) return null; // já é de outra conta: a papelaria resolve
        cliente.LigarConta(usuario.Id, agora);
        await banco.SaveChangesAsync(ct);
        return cliente.Id;
    }
}
