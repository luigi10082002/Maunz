using MailKit;
using MailKit.Net.Smtp;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Maunz.Api.Modulos.Avisos;

/// <summary>
/// Envia os avisos pendentes (outbox <c>notificacao</c>). Cada um fica travado na própria transação
/// (<c>SKIP LOCKED</c>): dois despachantes nunca pegam o mesmo. Se o processo cair entre o envio e a gravação,
/// o aviso sai de novo, com o mesmo Message-Id.
/// </summary>
public sealed class Despachante(MaunzDbContext banco, IOptions<OpcoesEmail> opcoes, TimeProvider relogio, ILogger<Despachante> log)
{
    private const int Lote = 100;

    /// <summary>Devolve quantos saíram.</summary>
    public async Task<int> EnviarPendentesAsync(CancellationToken ct)
    {
        var email = opcoes.Value;
        if (string.IsNullOrWhiteSpace(email.Servidor)) return 0;

        var papelaria = await banco.Papelarias.AsNoTracking().Select(p => p.Nome).SingleAsync(ct);
        var enviados = 0;
        for (var i = 0; i < Lote; i++)
        {
            banco.ChangeTracker.Clear();
            await using var transacao = await banco.Database.BeginTransactionAsync(ct);
            var agora = relogio.GetUtcNow();
            var aviso = (await banco.Notificacoes.FromSql($"""
                SELECT * FROM notificacao WHERE enviado_em IS NULL AND proxima_tentativa_em <= {agora}
                ORDER BY proxima_tentativa_em LIMIT 1 FOR UPDATE SKIP LOCKED
                """).ToListAsync(ct)).SingleOrDefault();
            if (aviso is null) break;

            try
            {
                await EnviarAsync(await MontarAsync(aviso, papelaria, email, ct), email, ct);
                aviso.Enviada(relogio.GetUtcNow());
                enviados++;
            }
            catch (Exception erro) when (!ct.IsCancellationRequested)
            {
                aviso.Falhou($"{erro.GetType().Name}: {erro.Message}", relogio.GetUtcNow());
                log.LogWarning("Aviso {Id} não saiu (tentativa {Tentativa}): {Erro}", aviso.Id, aviso.Tentativas, erro.GetType().Name);
            }
            // Sem o token: o que já saiu precisa ficar marcado.
            await banco.SaveChangesAsync(CancellationToken.None);
            await transacao.CommitAsync(CancellationToken.None);
        }
        return enviados;
    }

    private async Task<MimeMessage> MontarAsync(Notificacao aviso, string papelaria, OpcoesEmail email, CancellationToken ct)
    {
        var destino = await banco.Usuarios.Where(u => u.Id == aviso.UsuarioId).Select(u => u.Email).SingleAsync(ct);
        var pedido = await banco.Pedidos.Where(p => p.Id == aviso.PedidoId).Select(p => (int?)p.Numero).SingleOrDefaultAsync(ct);
        var (assunto, corpo) = ModeloDeEmail.Montar(aviso.Tipo, pedido, papelaria, email.EnderecoDoSite);

        var mensagem = new MimeMessage { Subject = assunto, Body = new TextPart("plain") { Text = corpo }, MessageId = $"{aviso.Id}@maunz" };
        mensagem.From.Add(new MailboxAddress(papelaria, email.Remetente));
        mensagem.To.Add(MailboxAddress.Parse(destino));
        return mensagem;
    }

    private static async Task EnviarAsync(MimeMessage mensagem, OpcoesEmail email, CancellationToken ct)
    {
        using var smtp = new SmtpClient { Timeout = 15_000 };
        await smtp.ConnectAsync(email.Servidor, email.Porta, email.Seguranca, ct);
        if (email.Usuario.Length > 0) await smtp.AuthenticateAsync(email.Usuario, email.Senha, ct);
        await smtp.SendAsync(new SendRequest(mensagem), ct);
        try { await smtp.DisconnectAsync(true, ct); }
        catch (Exception) { /* o e-mail já foi aceito: falha ao se despedir não pode repetir o envio */ }
    }
}
