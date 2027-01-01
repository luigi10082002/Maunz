using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Privacidade.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Privacidade.Aplicacao;

public enum SituacaoDaAnonimizacao { Feita, NaoEncontrado, VersaoAntiga, PedidoAberto, FotosNaoApagadas }

/// <summary>A conta no Keycloak: "removida", "pendente" (repetir tenta de novo), "mantida" (é da equipe) ou "sem_conta".</summary>
public sealed record ResultadoDaAnonimizacao(SituacaoDaAnonimizacao Situacao, DateTimeOffset? AnonimizadoEm = null, string Conta = "sem_conta");

/// <summary>
/// Exclusão dos dados do titular (RN74): apaga o que identifica a pessoa (cadastro, conta, textos livres e fotos) e mantém
/// pedidos, cobranças e recebimentos (RN51). Tudo numa transação; as fotos saem do armazenamento por último, e a conta no
/// Keycloak depois. Texto livre novo em qualquer tabela precisa entrar aqui.
/// </summary>
public sealed class Anonimizacao(MaunzDbContext banco, Armazenamento armazenamento, IContasNoKeycloak keycloak, UsuarioAtual atual,
    TimeProvider relogio, ILogger<Anonimizacao> log)
{
    private const string Removido = "Removido."; // onde o banco não aceita texto vazio
    private const string ContaMantida = "conta_mantida";

    /// <summary>A falha no Keycloak aparece mesmo quando a conta da equipe ficou.</summary>
    private static string Conta(string remocao, bool daEquipe) => daEquipe && remocao != "pendente" ? "mantida" : remocao;

    public async Task<ResultadoDaAnonimizacao> ExecutarAsync(Guid clienteId, int versao, CancellationToken ct)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        // A trava do cadastro também segura quem tente criar um pedido para ele agora.
        var cliente = (await banco.Clientes.FromSql($"SELECT * FROM cliente WHERE id = {clienteId} FOR UPDATE")
            .IgnoreQueryFilters().ToListAsync(ct)).SingleOrDefault();
        if (cliente is null) return new(SituacaoDaAnonimizacao.NaoEncontrado);
        if (cliente.AnonimizadoEm is { } antes)
        {
            // Repetir não muda os dados; só insiste na conta que ficou no Keycloak.
            await transacao.CommitAsync(ct);
            // As contas anonimizadas são as da auditoria daquele instante: inclui a de mesmo e-mail que não era ligada ao cadastro.
            var subs = await banco.Usuarios
                .Where(u => banco.Auditorias.Any(a => a.Tabela == "usuario" && a.RegistroId == u.Id && a.CriadoEm == antes))
                .Select(u => u.KeycloakSub).ToListAsync(ct);
            var marcas = await banco.Auditorias.Where(a => a.Tabela == "cliente" && a.RegistroId == clienteId && a.CriadoEm == antes)
                .Select(a => a.Alteracoes).ToListAsync(ct);
            return new(SituacaoDaAnonimizacao.Feita, antes,
                Conta(await RemoverAsync(subs, ct), marcas.Any(m => m?.Contains(ContaMantida) == true)));
        }
        if (cliente.Versao != versao) return new(SituacaoDaAnonimizacao.VersaoAntiga);

        var pedidos = await banco.Pedidos.FromSql($"SELECT * FROM pedido WHERE cliente_id = {clienteId} ORDER BY id FOR UPDATE")
            .AsNoTracking().ToListAsync(ct);
        if (pedidos.Any(p => p.Status is not (StatusPedido.Entregue or StatusPedido.Cancelado))) return new(SituacaoDaAnonimizacao.PedidoAberto);
        var ids = pedidos.Select(p => p.Id).ToArray();
        var agora = relogio.GetUtcNow();

        var (contas, daEquipe) = await ContasAsync(cliente, ct);
        var usuarios = contas.Select(u => u.Id).ToArray();
        var fotos = await FotosAsync(daEquipe ? null : cliente.UsuarioId, ids, ct);

        await LimparTextosAsync(clienteId, ids, usuarios, ct);
        foreach (var conta in contas)
        {
            conta.Anonimizar(agora);
            banco.Add(new Auditoria(atual.Id, "usuario", conta.Id, AcaoAuditoria.Alterou, null, agora));
        }
        foreach (var pedido in await banco.PedidosTitular.Where(p => p.ClienteId == clienteId && p.Status == PedidoTitular.Pendente).ToListAsync(ct))
        {
            pedido.Concluir(atual.Id, agora);
            banco.Add(new Auditoria(atual.Id, "pedido_titular", pedido.Id, AcaoAuditoria.Alterou, null, agora));
        }
        foreach (var foto in fotos)
        {
            foto.MarcarExcluido(agora);
            banco.Add(new Auditoria(atual.Id, "arquivo", foto.Id, AcaoAuditoria.Excluiu, null, agora));
        }
        cliente.Anonimizar(atual.Id, agora);
        if (daEquipe)
        {
            cliente.Desligar(); // a conta continua sendo da equipe, sem ligação com este cadastro
            // Sem a ligação, é esta linha que faz a repetição responder "mantida".
            banco.Add(new Auditoria(atual.Id, "cliente", clienteId, AcaoAuditoria.Alterou, $$"""{"campos":["{{ContaMantida}}"]}""", agora));
        }
        await banco.SaveChangesAsync(ct);

        // Por último, quando o banco já aceitou tudo. A confirmação é um pedido explícito: vale mesmo com "Fotos:SimularExclusao",
        // que é da rotina automática. Se o armazenamento falhar, nada é gravado e dá para repetir.
        try
        {
            foreach (var foto in fotos)
            {
                await armazenamento.ApagarAsync(foto.Chave, ct);
                await armazenamento.ApagarAsync(Arquivo.ChaveDeImpressao(foto.Chave), ct);
            }
        }
        catch (Exception erro) when (!ct.IsCancellationRequested)
        {
            log.LogError(erro, "Não foi possível apagar as fotos do cliente {Cliente}; nada foi anonimizado.", clienteId);
            return new(SituacaoDaAnonimizacao.FotosNaoApagadas);
        }
        await transacao.CommitAsync(ct);

        return new(SituacaoDaAnonimizacao.Feita, agora, Conta(await RemoverAsync(contas.Select(u => u.KeycloakSub).ToList(), ct), daEquipe));
    }

    /// <summary>A conta ligada e a de mesmo e-mail que nunca foi confirmada. Conta com papel da equipe fica como está.</summary>
    private async Task<(List<Usuario> Contas, bool DaEquipe)> ContasAsync(Cliente cliente, CancellationToken ct)
    {
        var email = cliente.Email?.ToLowerInvariant();
        var candidatas = await banco.Usuarios.Include(u => u.Papeis)
            .Where(u => u.Id == cliente.UsuarioId
                || (email != null && u.Email.ToLower() == email && !banco.Clientes.IgnoreQueryFilters().Any(c => c.UsuarioId == u.Id)))
            .ToListAsync(ct);
        static bool Equipe(Usuario u) => u.Papeis.Any(p => p.Papel != PapelAcesso.Cliente);
        return (candidatas.Where(u => !Equipe(u)).ToList(), candidatas.Any(u => u.Id == cliente.UsuarioId && Equipe(u)));
    }

    /// <summary>Travadas, para ninguém as ligar a outro pedido no meio. Foto usada no pedido de outro cliente fica.</summary>
    private async Task<List<Arquivo>> FotosAsync(Guid? usuarioId, Guid[] pedidos, CancellationToken ct)
    {
        var alheias = (from x in banco.ItemArquivos
                       join i in banco.Itens on x.ItemId equals i.Id
                       join v in banco.PedidoVersoes on i.VersaoId equals v.Id
                       where !pedidos.Contains(v.PedidoId)
                       select x.ArquivoId)
            .Union(from x in banco.SolicitacaoArquivos
                   join s in banco.Solicitacoes on x.SolicitacaoId equals s.Id
                   where !pedidos.Contains(s.PedidoId)
                   select x.ArquivoId);
        var ids = await CopiaDosDados.DoTitular(banco, usuarioId, pedidos).Where(a => !alheias.Contains(a.Id)).Select(a => a.Id).ToArrayAsync(ct);
        return await banco.Arquivos.FromSql($"SELECT * FROM arquivo WHERE id = ANY ({ids}) AND excluido_em IS NULL ORDER BY id FOR UPDATE").ToListAsync(ct);
    }

    private async Task LimparTextosAsync(Guid cliente, Guid[] pedidos, Guid[] usuarios, CancellationToken ct)
    {
        // Os gatilhos de imutabilidade só deixam limpar estas colunas, e só nesta transação.
        await banco.Database.ExecuteSqlRawAsync("SET LOCAL maunz.anonimizacao = 'on'", ct);
        await banco.Database.ExecuteSqlAsync($"""
            UPDATE item_versao SET personalizacao = jsonb_strip_nulls(jsonb_build_object('versao_formato', personalizacao->'versao_formato'))
            WHERE versao_id IN (SELECT id FROM pedido_versao WHERE pedido_id = ANY ({pedidos}));
            UPDATE comentario SET texto = {Removido} WHERE pedido_id = ANY ({pedidos});
            UPDATE solicitacao SET descricao = NULL, itens = NULL, resposta = CASE WHEN resposta IS NOT NULL THEN {Removido} END WHERE pedido_id = ANY ({pedidos});
            UPDATE historico_status SET observacao = NULL WHERE observacao IS NOT NULL AND pedido_id = ANY ({pedidos});
            UPDATE recebimento SET motivo_estorno = {Removido}
            WHERE motivo_estorno IS NOT NULL AND conta_id IN (SELECT id FROM conta_receber WHERE pedido_id = ANY ({pedidos}));
            UPDATE devolucao SET motivo = {Removido} WHERE pedido_id = ANY ({pedidos});
            DELETE FROM notificacao WHERE enviado_em IS NULL AND usuario_id = ANY ({usuarios});
            UPDATE notificacao SET ultimo_erro = NULL WHERE usuario_id = ANY ({usuarios}) OR pedido_id = ANY ({pedidos});
            UPDATE pedido_titular SET motivo = NULL WHERE cliente_id = {cliente};
            """, ct);
        await banco.Database.ExecuteSqlRawAsync("SET LOCAL maunz.anonimizacao = 'off'", ct);
    }

    private async Task<string> RemoverAsync(IReadOnlyList<Guid> contas, CancellationToken ct)
    {
        if (contas.Count == 0) return "sem_conta";
        var todas = true;
        foreach (var sub in contas) todas &= await keycloak.RemoverAsync(sub, ct);
        return todas ? "removida" : "pendente";
    }
}
