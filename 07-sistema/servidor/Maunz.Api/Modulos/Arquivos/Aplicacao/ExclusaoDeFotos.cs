using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Arquivos.Aplicacao;

/// <summary>
/// Apaga as fotos vencidas (RN64, RN73): só quando <b>todos</b> os pedidos que usam a foto venceram. Entregue conta da entrega;
/// cancelado e rascunho, da última mudança, no histórico ou no próprio pedido (RN108); qualquer outra situação não vence. Foto sem pedido conta do envio.
/// Sem prazo configurado, nada é apagado. Na dúvida (data ausente), a foto fica.
/// O banco grava a exclusão antes de o armazenamento apagar: nunca sobra foto viva sem arquivo.
/// </summary>
public sealed class ExclusaoDeFotos(MaunzDbContext banco, Armazenamento armazenamento, TimeProvider relogio, IConfiguration config,
    ILogger<ExclusaoDeFotos> log)
{
    private const int Lote = 100;

    /// <summary>Devolve quantas fotos tiveram o arquivo apagado (na simulação, quantas seriam).</summary>
    public async Task<int> ApagarVencidasAsync(CancellationToken ct)
    {
        var total = 0;
        var depois = Guid.Empty;
        // Foto já apagada no sistema: o objeto sai mesmo sem prazo e na simulação (RN114).
        while (await PendentesAsync(depois, ct) is { Count: > 0 } lote)
        {
            depois = lote[^1];
            foreach (var id in lote)
                if (await TentarAsync(id, () => ApagarObjetoAsync(id, ct), ct)) total++;
        }

        var dias = await banco.Papelarias.Select(p => p.DiasRetencaoFoto).SingleAsync(ct);
        if (dias is null) return total;
        var limite = relogio.GetUtcNow().AddDays(-dias.Value);
        // "Fotos:SimularExclusao" = só registra o que sairia. Ligado até alguém conferir o registro e desligar.
        var simular = config.GetValue("Fotos:SimularExclusao", true);

        depois = Guid.Empty;
        while (await VencidasAsync(limite, depois, null, ct) is { Count: > 0 } lote)
        {
            depois = lote[^1];
            foreach (var id in lote)
            {
                if (simular)
                {
                    log.LogInformation("Simulação: a foto {Arquivo} seria apagada.", id);
                    total++;
                }
                else if (await TentarAsync(id, async () => await MarcarAsync(id, limite, ct) && await ApagarObjetoAsync(id, ct), ct))
                {
                    total++;
                }
            }
        }
        return total;
    }

    // Uma foto que o banco não deixe gravar não segura as demais; a próxima rodada tenta de novo.
    private async Task<bool> TentarAsync(Guid id, Func<Task<bool>> apagar, CancellationToken ct)
    {
        try
        {
            return await apagar();
        }
        catch (Exception erro) when (!ct.IsCancellationRequested)
        {
            log.LogError(erro, "Não foi possível registrar a exclusão da foto {Arquivo}.", id);
            return false;
        }
    }

    private Task<List<Guid>> PendentesAsync(Guid depois, CancellationToken ct) =>
        banco.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM arquivo
            WHERE excluido_em IS NOT NULL AND objeto_apagado_em IS NULL AND id > {depois}
            ORDER BY id
            LIMIT {Lote}
            """).ToListAsync(ct);

    private Task<List<Guid>> VencidasAsync(DateTimeOffset limite, Guid depois, Guid? so, CancellationToken ct) =>
        banco.Database.SqlQuery<Guid>($"""
            SELECT a.id AS "Value" FROM arquivo a
            WHERE a.excluido_em IS NULL AND a.tipo IN ('foto', 'referencia') AND a.criado_em < {limite}
              AND a.id > {depois} AND ({so}::uuid IS NULL OR a.id = {so}::uuid)
              AND NOT EXISTS (
                SELECT 1 FROM pedido p
                WHERE p.id IN (
                    SELECT v.pedido_id FROM item_arquivo x
                      JOIN item_versao i ON i.id = x.item_id JOIN pedido_versao v ON v.id = i.versao_id
                    WHERE x.arquivo_id = a.id
                    UNION SELECT s.pedido_id FROM solicitacao_arquivo x JOIN solicitacao s ON s.id = x.solicitacao_id
                    WHERE x.arquivo_id = a.id)
                  AND coalesce(CASE
                        WHEN p.status = 'entregue' THEN p.entregue_em
                        WHEN p.status IN ('cancelado', 'rascunho') THEN greatest(p.atualizado_em,
                            (SELECT max(h.criado_em) FROM historico_status h WHERE h.pedido_id = p.id))
                      END, 'infinity') >= {limite})
            ORDER BY a.id
            LIMIT {Lote}
            """).ToListAsync(ct);

    /// <summary>Passo 1: a foto vencida passa a apagada no sistema, sem tocar no armazenamento.</summary>
    private async Task<bool> MarcarAsync(Guid id, DateTimeOffset limite, CancellationToken ct)
    {
        banco.ChangeTracker.Clear();
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        // Outro processo com a foto, ou alguém mexendo num pedido dela: fica para a próxima rodada, sem esperar.
        var travada = await banco.Arquivos
            .FromSql($"SELECT * FROM arquivo WHERE id = {id} AND excluido_em IS NULL FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct);
        if (travada is not [var arquivo] || !await TravarPedidosAsync(id, ct)) return false;
        // Conferido de novo já com as travas: um pedido pode ter passado a usar a foto, ou mudado de situação.
        if ((await VencidasAsync(limite, Guid.Empty, id, ct)).Count == 0) return false;

        var agora = relogio.GetUtcNow();
        arquivo.IniciarExclusao(agora);
        banco.Add(new Auditoria(null, "arquivo", id, AcaoAuditoria.Excluiu, null, agora));
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return true;
    }

    /// <summary>Passo 2: apaga o conteúdo de uma foto já marcada e confirma. Se falhar, fica pendente.</summary>
    private async Task<bool> ApagarObjetoAsync(Guid id, CancellationToken ct)
    {
        banco.ChangeTracker.Clear();
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var travada = await banco.Arquivos
            .FromSql($"SELECT * FROM arquivo WHERE id = {id} AND excluido_em IS NOT NULL AND objeto_apagado_em IS NULL FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct);
        if (travada is not [var arquivo]) return false;

        var apagado = false;
        try
        {
            // Apagar chave que já não existe não é erro: repetir depois de uma queda é seguro.
            await armazenamento.ApagarAsync(arquivo.Chave, ct);
            await armazenamento.ApagarAsync(Arquivo.ChaveDeImpressao(arquivo.Chave), ct);
            arquivo.ConfirmarObjetoApagado(relogio.GetUtcNow());
            apagado = true;
        }
        catch (Exception erro) when (!ct.IsCancellationRequested)
        {
            log.LogError(erro, "Não foi possível apagar a foto {Arquivo}; a próxima rodada tenta de novo.", id);
            arquivo.FalharExclusao($"{erro.GetType().Name}: {erro.Message}");
        }
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return apagado;
    }

    /// <summary>Falso se algum pedido que usa a foto está travado por outra transação.</summary>
    private async Task<bool> TravarPedidosAsync(Guid arquivo, CancellationToken ct)
    {
        var usam = await (
            from x in banco.ItemArquivos
            join i in banco.Itens on x.ItemId equals i.Id
            join v in banco.PedidoVersoes on i.VersaoId equals v.Id
            where x.ArquivoId == arquivo
            select v.PedidoId)
            .Union(
                from x in banco.SolicitacaoArquivos
                join s in banco.Solicitacoes on x.SolicitacaoId equals s.Id
                where x.ArquivoId == arquivo
                select s.PedidoId)
            .ToArrayAsync(ct);
        var travados = await banco.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM pedido WHERE id = ANY ({usam}) FOR UPDATE SKIP LOCKED")
            .ToListAsync(ct);
        return travados.Count == usam.Length;
    }
}
