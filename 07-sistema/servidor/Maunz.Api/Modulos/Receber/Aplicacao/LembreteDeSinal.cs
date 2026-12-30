using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Receber.Aplicacao;

/// <summary>
/// Lembra o papeleiro do pedido parado em "Aguardando sinal" há mais dias que o limite da papelaria (RN48, CA47).
/// Uma vez por pedido: a própria linha na outbox é a marca de que já foi lembrado.
/// </summary>
public sealed class LembreteDeSinal(MaunzDbContext banco, TimeProvider relogio)
{
    public const string Tipo = "lembrete_sinal";

    /// <summary>Devolve quantos pedidos ganharam o lembrete.</summary>
    public async Task<int> GravarAsync(CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var limite = agora.AddDays(-await banco.Papelarias.Select(p => p.DiasLembreteSinal).SingleAsync(ct));
        var papeleiros = await banco.Usuarios.Where(u => u.Ativo && u.Papeis.Any(p => p.Papel == PapelAcesso.Papeleiro))
            .Select(u => u.Id).ToListAsync(ct);
        if (papeleiros.Count == 0) return 0;

        var atrasados = await banco.Pedidos
            .Where(p => p.Status == StatusPedido.AguardandoSinal
                && !banco.Notificacoes.Any(n => n.PedidoId == p.Id && n.Tipo == Tipo)
                && banco.Historicos.Where(h => h.PedidoId == p.Id && h.Para == StatusPedido.AguardandoSinal).Max(h => h.CriadoEm) < limite)
            .Select(p => p.Id).ToListAsync(ct);

        var lembrados = 0;
        foreach (var id in atrasados)
        {
            banco.ChangeTracker.Clear();
            await using var transacao = await banco.Database.BeginTransactionAsync(ct);
            // Com o pedido travado: o sinal pago agora há pouco, ou outro processo, podem ter chegado antes.
            var pedido = await PedidoFluxoRotas.TravarAsync(banco, id, ct);
            if (pedido?.Status != StatusPedido.AguardandoSinal
                || await banco.Notificacoes.AnyAsync(n => n.PedidoId == id && n.Tipo == Tipo, ct)) continue;
            banco.AddRange(papeleiros.Select(u => new Notificacao(u, id, Tipo, agora)));
            await banco.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
            lembrados++;
        }
        return lembrados;
    }
}
