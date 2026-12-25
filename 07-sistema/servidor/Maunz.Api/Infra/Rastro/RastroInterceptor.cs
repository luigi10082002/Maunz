using System.Text.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Maunz.Api.Infra.Rastro;

/// <summary>
/// O único lugar que preenche o rastro dos cadastros (quem e quando criou e alterou) e grava a auditoria.
/// A auditoria guarda só ids e nomes de campos, nunca dados pessoais (RN51).
/// </summary>
public sealed class RastroInterceptor(UsuarioAtual atual, TimeProvider relogio) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData evento, InterceptionResult<int> resultado)
    {
        Anotar(evento.Context);
        return resultado;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData evento, InterceptionResult<int> resultado, CancellationToken ct = default)
    {
        Anotar(evento.Context);
        return ValueTask.FromResult(resultado);
    }

    private void Anotar(DbContext? banco)
    {
        if (banco is null) return;
        var agora = relogio.GetUtcNow();
        var usuario = atual.Id;

        foreach (var entrada in banco.ChangeTracker.Entries<RegistroComRastro>().ToList())
        {
            var tabela = entrada.Metadata.GetTableName()!;
            var id = entrada.Entity.Id;

            if (entrada.State == EntityState.Added)
            {
                entrada.Property(x => x.CriadoEm).CurrentValue = agora;
                entrada.Property(x => x.CriadoPor).CurrentValue = usuario;
                Definir(entrada, agora, usuario);
                banco.Add(new Auditoria(usuario, tabela, id, AcaoAuditoria.Criou, null, agora));
            }
            else if (entrada.State == EntityState.Modified)
            {
                var excluiu = entrada.Entity is RegistroRastreado { ExcluidoEm: not null } && entrada.Property(nameof(RegistroRastreado.ExcluidoEm)).IsModified;
                Definir(entrada, agora, usuario);
                banco.Add(new Auditoria(usuario, tabela, id, excluiu ? AcaoAuditoria.Excluiu : AcaoAuditoria.Alterou, excluiu ? null : Campos(entrada), agora));
            }
            else if (entrada.State == EntityState.Deleted) // só o rascunho de pedido é apagado de verdade
            {
                banco.Add(new Auditoria(usuario, tabela, id, AcaoAuditoria.Excluiu, null, agora));
            }
        }
    }

    private static void Definir(EntityEntry<RegistroComRastro> entrada, DateTimeOffset agora, Guid? usuario)
    {
        entrada.Property(x => x.AtualizadoEm).CurrentValue = agora;
        entrada.Property(x => x.AtualizadoPor).CurrentValue = usuario;
    }

    /// <summary>Nomes (colunas) dos campos de negócio que mudaram, sem os valores.</summary>
    private static string Campos(EntityEntry<RegistroComRastro> entrada)
    {
        var rastro = new[] { "versao", "atualizado_em", "atualizado_por", "excluido_em" };
        var mudados = entrada.Properties
            .Where(p => p.IsModified && !p.Metadata.IsPrimaryKey())
            .Select(p => p.Metadata.GetColumnName())
            .Where(c => !rastro.Contains(c))
            .Concat(entrada.Entity.RelacoesAlteradas());
        return JsonSerializer.Serialize(new { campos = mudados });
    }
}
