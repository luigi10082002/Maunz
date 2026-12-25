using System.Globalization;
using System.Text.Json;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Pedidos.Entrega;

/// <summary>As fotos que um pedido pode usar e a conferência delas no envio. <paramref name="pedidoId"/> nulo é pedido novo.</summary>
public sealed class FotosDoPedido(MaunzDbContext banco, UsuarioAtual usuario, Guid clienteId, Guid? pedidoId)
{
    /// <summary>
    /// Valem a foto de quem está gravando, a que já está no pedido e, para o papeleiro, a enviada pela conta do cliente.
    /// </summary>
    public async Task<List<ErroCampo>> ConferirAsync(PersonalizacaoGravada personalizacao, CancellationToken ct)
    {
        var erros = new List<ErroCampo>();
        foreach (var (face, fundo) in personalizacao.PorFace())
        {
            var vale = await banco.Arquivos.AnyAsync(a => a.Id == fundo.ArquivoId && a.Tipo == TipoArquivo.Foto && a.ExcluidoEm == null
                && (a.UsuarioId == usuario.Id
                    || (usuario.Papeleiro && banco.Clientes.IgnoreQueryFilters().Any(c => c.Id == clienteId && c.UsuarioId == a.UsuarioId))
                    || banco.ItemArquivos.Any(x => x.ArquivoId == a.Id && banco.Itens.Any(i => i.Id == x.ItemId
                        && banco.PedidoVersoes.Any(v => v.Id == i.VersaoId && v.PedidoId == pedidoId)))), ct);
            if (!vale) erros.Add(new($"personalizacao.fundos.{PedidoRotas.Texto(face)}.arquivoId", "Foto não encontrada."));
        }
        return erros;
    }

    /// <summary>CA100: nenhuma foto abaixo de 200 dpi no tamanho da área de imagem copiada no item.</summary>
    public static async Task<List<ErroCampo>> BorradasAsync(MaunzDbContext banco, IReadOnlyList<ItemVersao> itens, CancellationToken ct)
    {
        var ids = itens.SelectMany(i => i.Arquivos.Select(a => a.ArquivoId)).Distinct().ToList();
        var fotos = await banco.Arquivos.AsNoTracking().Where(a => ids.Contains(a.Id) && a.ExcluidoEm == null).ToDictionaryAsync(a => a.Id, ct);
        var erros = new List<ErroCampo>();
        for (var n = 0; n < itens.Count; n++)
        {
            var copia = JsonSerializer.Deserialize<CopiaModelo>(itens[n].ModeloCopia, JsonSerializerOptions.Web)!;
            foreach (var (face, fundo) in PersonalizacaoGravada.Ler(itens[n].Personalizacao).PorFace())
            {
                var campo = $"itens[{n}].personalizacao.fundos.{PedidoRotas.Texto(face)}";
                var qual = $"A foto {(face == FacePeca.Frente ? "da frente" : "do verso")} do item {n + 1} ({copia.Nome})";
                if (!fotos.TryGetValue(fundo.ArquivoId, out var foto))
                {
                    erros.Add(new(campo, $"{qual} não está mais disponível. Envie de novo."));
                    continue;
                }
                var area = copia.Areas.Where(a => a.Face == face && a.Tipo == TipoArea.Imagem).MaxBy(a => a.LarguraMm * a.AlturaMm)!;
                if (!QualidadeDaFoto.Borrada(foto.LarguraPx!.Value, foto.AlturaPx!.Value, area.LarguraMm, area.AlturaMm, fundo.Zoom)) continue;
                var dpi = Math.Floor(QualidadeDaFoto.Dpi(foto.LarguraPx.Value, foto.AlturaPx.Value, area.LarguraMm, area.AlturaMm, fundo.Zoom) * 10) / 10;
                erros.Add(new(campo, $"{qual} vai sair borrada: tem {dpi.ToString("0.#", CultureInfo.GetCultureInfo("pt-BR"))} dpi no tamanho impresso "
                    + "e precisa de 200. Diminua o zoom ou use uma foto maior."));
            }
        }
        return erros;
    }
}
