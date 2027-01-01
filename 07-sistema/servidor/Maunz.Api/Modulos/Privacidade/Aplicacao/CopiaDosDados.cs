using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Privacidade.Aplicacao;

/// <summary>
/// A cópia dos dados do titular (RN76): tudo que é dele, sem a anotação interna do cadastro, sem custos de produção e sem quem da equipe
/// fez o quê. Cada campo é escolhido aqui, para que coluna nova não vaze sozinha.
/// </summary>
public sealed class CopiaDosDados(MaunzDbContext banco, Armazenamento armazenamento, TimeProvider relogio)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // é um arquivo para a pessoa ler: os acentos ficam como são
    };

    private sealed record Foto(Guid Id, string Chave, string Tipo, DateTimeOffset EnviadaEm);

    /// <summary>Lê o banco já; o ZIP só é escrito quando a resposta chama a função devolvida. Nulo se o cliente não existe.</summary>
    public async Task<Func<Stream, CancellationToken, Task>?> PrepararAsync(Guid clienteId, CancellationToken ct)
    {
        // O cadastro excluído continua guardado: o titular ainda tem direito à cópia.
        var cliente = await banco.Clientes.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(c => c.Id == clienteId, ct);
        if (cliente is null) return null;

        var conta = await banco.Usuarios.AsNoTracking().Where(u => u.Id == cliente.UsuarioId)
            .Select(u => new { u.Nome, u.Email, u.Telefone, u.CriadoEm }).SingleOrDefaultAsync(ct);
        var pedidos = await banco.Pedidos.AsNoTracking().Where(p => p.ClienteId == clienteId).OrderBy(p => p.Numero).ToListAsync(ct);
        var ids = pedidos.Select(p => p.Id).ToArray();
        var versoes = await banco.PedidoVersoes.AsNoTracking().Where(v => ids.Contains(v.PedidoId))
            .Include(v => v.Itens).ThenInclude(i => i.Opcoes).OrderBy(v => v.Numero).AsSplitQuery().ToListAsync(ct);
        var historicos = await banco.Historicos.AsNoTracking().Where(h => ids.Contains(h.PedidoId)).OrderBy(h => h.CriadoEm).ToListAsync(ct);
        var comentarios = await banco.Comentarios.AsNoTracking().Where(c => ids.Contains(c.PedidoId)).OrderBy(c => c.CriadoEm).ToListAsync(ct);
        var solicitacoes = await banco.Solicitacoes.AsNoTracking().Where(s => ids.Contains(s.PedidoId)).OrderBy(s => s.CriadoEm).ToListAsync(ct);
        var contas = await banco.ContasReceber.AsNoTracking().Where(c => ids.Contains(c.PedidoId)).ToListAsync(ct);
        var contaIds = contas.Select(c => c.Id).ToArray();
        var recebimentos = await banco.Recebimentos.AsNoTracking().Where(r => contaIds.Contains(r.ContaId)).OrderBy(r => r.CriadoEm).ToListAsync(ct);
        var devolucoes = await banco.Devolucoes.AsNoTracking().Where(d => ids.Contains(d.PedidoId)).OrderBy(d => d.CriadoEm).ToListAsync(ct);
        var fotos = await FotosAsync(cliente.UsuarioId, ids, ct);

        object Dados(IReadOnlyList<object> fotosIncluidas) => new
        {
            geradoEm = relogio.GetUtcNow(),
            cadastro = new { cliente.Nome, cliente.Email, cliente.Telefone, cliente.Cpf, cliente.CriadoEm },
            conta,
            pedidos = pedidos.Select(p => new
            {
                p.Numero,
                canal = PedidoRotas.Texto(p.Canal),
                situacao = PedidoRotas.Texto(p.Status),
                p.CriadoEm,
                p.FechadoEm,
                p.EntregaPrevista,
                p.EntregueEm,
                p.TermosAceitosEm,
                p.TermosVersao,
                versoes = versoes.Where(v => v.PedidoId == p.Id).Select(v => new
                {
                    v.Numero,
                    v.Ajuste,
                    v.Total,
                    v.PercentualSinal,
                    v.PrazoProducaoDias,
                    v.AceitoClienteEm,
                    v.AceitoPapeleiroEm,
                    itens = v.Itens.OrderBy(i => i.Sequencia).Select(i => new
                    {
                        modelo = JsonSerializer.Deserialize<CopiaModelo>(i.ModeloCopia, JsonSerializerOptions.Web)!.Nome,
                        i.Quantidade,
                        i.PrecoUnitario,
                        i.GrossuraMm,
                        opcoes = i.Opcoes.Select(o => new { parte = o.ParteCodigo, opcao = o.NomeOpcao, o.Acrescimo }),
                        personalizacao = JsonSerializer.Deserialize<JsonElement>(i.Personalizacao),
                    }),
                }),
                historico = historicos.Where(h => h.PedidoId == p.Id).Select(h => new
                {
                    de = h.De is { } de ? PedidoRotas.Texto(de) : null,
                    para = PedidoRotas.Texto(h.Para),
                    h.Observacao,
                    h.CriadoEm,
                }),
                comentarios = comentarios.Where(c => c.PedidoId == p.Id)
                    .Select(c => new { autor = c.AutorId == cliente.UsuarioId ? "cliente" : "papelaria", c.Texto, c.CriadoEm }),
                solicitacoes = solicitacoes.Where(s => s.PedidoId == p.Id).Select(s => new
                {
                    tipo = PedidoRotas.Texto(s.Tipo),
                    situacao = PedidoRotas.Texto(s.Status),
                    s.Descricao,
                    itens = s.Itens == null ? (JsonElement?)null : JsonSerializer.Deserialize<JsonElement>(s.Itens),
                    s.Resposta,
                    s.NovaEntrega,
                    s.CriadoEm,
                    s.RespondidoEm,
                }),
                cobrancas = contas.Where(c => c.PedidoId == p.Id).Select(c => new
                {
                    tipo = PedidoRotas.Texto(c.Tipo),
                    c.Valor,
                    c.Vencimento,
                    c.CanceladaEm,
                    recebimentos = recebimentos.Where(r => r.ContaId == c.Id).Select(r => new
                    {
                        r.Valor,
                        forma = PedidoRotas.Texto(r.Forma),
                        r.Parcelas,
                        r.RecebidoEm,
                        r.EstornadoEm,
                        r.MotivoEstorno,
                    }),
                }),
                devolucoes = devolucoes.Where(d => d.PedidoId == p.Id).Select(d => new
                {
                    d.Valor,
                    forma = PedidoRotas.Texto(d.Forma),
                    d.DevolvidoEm,
                    causa = PedidoRotas.Texto(d.Causa),
                    d.CustoRetido,
                    d.Motivo,
                }),
            }),
            fotos = fotosIncluidas,
        };

        return async (saida, cancelar) =>
        {
            await using var resposta = new SaidaSemEsperaSincrona(saida); // fechada depois do ZIP
            await using var zip = await ZipArchive.CreateAsync(resposta, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancelar);
            var incluidas = new List<object>();
            foreach (var foto in fotos)
            {
                // A versão de impressão é a melhor que se guarda (o original enviado não fica).
                using var objeto = await armazenamento.AbrirAsync(Arquivo.ChaveDeImpressao(foto.Chave), cancelar);
                if (objeto is null) continue; // apagada entre a consulta e aqui
                var nome = $"fotos/{foto.Id}{Path.GetExtension(foto.Chave)}";
                await using (var destino = await zip.CreateEntry(nome, CompressionLevel.NoCompression).OpenAsync(cancelar))
                    await objeto.ResponseStream.CopyToAsync(destino, cancelar);
                incluidas.Add(new { arquivo = nome, foto.Id, foto.Tipo, foto.EnviadaEm });
            }
            // Por último: só lista as fotos que entraram mesmo.
            await using var json = await zip.CreateEntry("dados.json").OpenAsync(cancelar);
            await JsonSerializer.SerializeAsync(json, Dados(incluidas), Json, cancelar);
        };
    }

    /// <summary>As ainda guardadas: as que a conta enviou e as que estão nos pedidos do cliente (o balcão envia por ele).</summary>
    private async Task<List<Foto>> FotosAsync(Guid? usuarioId, Guid[] pedidos, CancellationToken ct)
    {
        var arquivos = await DoTitular(banco, usuarioId, pedidos).AsNoTracking().OrderBy(a => a.CriadoEm).ToListAsync(ct);
        return arquivos.Select(a => new Foto(a.Id, a.Chave, PedidoRotas.Texto(a.Tipo), a.CriadoEm)).ToList();
    }

    /// <summary>Fotos e referências ainda guardadas de um titular. A anonimização apaga o mesmo conjunto.</summary>
    internal static IQueryable<Arquivo> DoTitular(MaunzDbContext banco, Guid? usuarioId, Guid[] pedidos)
    {
        var itens = from v in banco.PedidoVersoes
                    join i in banco.Itens on v.Id equals i.VersaoId
                    where pedidos.Contains(v.PedidoId)
                    select i.Id;
        var solicitacoes = banco.Solicitacoes.Where(s => pedidos.Contains(s.PedidoId)).Select(s => s.Id);
        return banco.Arquivos
            .Where(a => a.ExcluidoEm == null && (a.Tipo == TipoArquivo.Foto || a.Tipo == TipoArquivo.Referencia)
                && (banco.ItemArquivos.Any(x => x.ArquivoId == a.Id && itens.Contains(x.ItemId))
                    || banco.SolicitacaoArquivos.Any(x => x.ArquivoId == a.Id && solicitacoes.Contains(x.SolicitacaoId))
                    // RN111: a conta que também é da equipe envia pelos outros no balcão; esses envios são deles.
                    || (a.UsuarioId == usuarioId
                        && !banco.ItemArquivos.Any(x => x.ArquivoId == a.Id && !itens.Contains(x.ItemId))
                        && !banco.SolicitacaoArquivos.Any(x => x.ArquivoId == a.Id && !solicitacoes.Contains(x.SolicitacaoId)))));
    }
}
