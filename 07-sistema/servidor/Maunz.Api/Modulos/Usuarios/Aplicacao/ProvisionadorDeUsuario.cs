using System.Security.Claims;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Usuarios.Aplicacao;

public sealed class TokenInvalidoException(string mensagem) : Exception(mensagem);

/// <summary>BUG01: o e-mail já é de outro <c>sub</c>. Ligar as contas sozinho permitiria tomar a conta alheia: a pessoa usa a forma antiga.</summary>
public sealed class EmailJaTemContaException() : Exception("Este e-mail já tem conta. Entre pela forma que usou antes.");

public sealed class ContaExcluidaException() : Exception("Os dados desta conta foram excluídos.");

/// <summary>Cria o usuário no primeiro acesso (pelo <c>sub</c> do Keycloak) e mantém nome, e-mail e papéis iguais ao token.</summary>
public sealed class ProvisionadorDeUsuario(MaunzDbContext banco, TimeProvider relogio)
{
    public async Task<Usuario> ObterOuCriarAsync(ClaimsPrincipal pessoa, CancellationToken ct)
    {
        var sub = Guid.TryParse(pessoa.FindFirstValue("sub"), out var s) ? s : throw new TokenInvalidoException("O token não tem um sub válido.");
        var email = pessoa.FindFirstValue("email") ?? throw new TokenInvalidoException("O token não tem e-mail.");
        var nome = pessoa.FindFirstValue("name") ?? pessoa.FindFirstValue("preferred_username") ?? email;
        var papeis = pessoa.FindAll(ClaimTypes.Role)
            .Select(c => PapelAcessoExtensoes.TentarLer(c.Value, out var p) ? (PapelAcesso?)p : null)
            .OfType<PapelAcesso>().ToHashSet();

        try
        {
            return await SincronizarAsync(sub, nome, email, papeis, ct);
        }
        catch (DbUpdateException)
        {
            // Duas primeiras chamadas ao mesmo tempo: a outra criou a linha. Tenta de novo, agora só atualizando.
            // Se o erro era outro, a segunda tentativa falha de novo e o erro sobe.
            banco.ChangeTracker.Clear();
            try
            {
                return await SincronizarAsync(sub, nome, email, papeis, ct);
            }
            catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, "usuario_email_unico"))
            {
                throw new EmailJaTemContaException();
            }
        }
    }

    private async Task<Usuario> SincronizarAsync(Guid sub, string nome, string email, IReadOnlySet<PapelAcesso> papeis, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var usuario = await banco.Usuarios.Include(u => u.Papeis).SingleOrDefaultAsync(u => u.KeycloakSub == sub, ct);

        if (usuario is null)
        {
            usuario = new Usuario(sub, nome, email, agora);
            usuario.SincronizarPapeis(papeis, agora);
            banco.Usuarios.Add(usuario);
            banco.Auditorias.Add(new Auditoria(usuario.Id, "usuario", usuario.Id, AcaoAuditoria.Criou, null, agora));
        }
        else
        {
            if (usuario.Anonimizado) throw new ContaExcluidaException(); // o token antigo não devolve o nome e o e-mail
            var mudouDados = usuario.AtualizarDados(nome, email, agora);
            var mudouPapeis = usuario.SincronizarPapeis(papeis, agora);
            if (mudouDados || mudouPapeis)
                banco.Auditorias.Add(new Auditoria(usuario.Id, "usuario", usuario.Id, AcaoAuditoria.Alterou, null, agora));
        }

        await banco.SaveChangesAsync(ct);
        return usuario;
    }
}
