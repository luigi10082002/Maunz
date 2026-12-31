using Maunz.Api.Infra.Banco;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Pedidos.Aplicacao;

/// <summary>Lê do banco o que <see cref="MontagemItem"/> precisa saber de um modelo.</summary>
public sealed class CatalogoDosItens(MaunzDbContext banco)
{
    private readonly Dictionary<Guid, CatalogoDoModelo?> _lidos = [];

    /// <summary>Cada modelo é lido uma vez por requisição.</summary>
    public async Task<CatalogoDoModelo?> DeAsync(Guid modeloId, CancellationToken ct)
    {
        if (!_lidos.TryGetValue(modeloId, out var catalogo)) _lidos[modeloId] = catalogo = await CarregarAsync(modeloId, ct);
        return catalogo;
    }

    public async Task<AvaliacaoDoItem> AvaliarAsync(ItemVersao item, CancellationToken ct) => AvaliacaoDoItem.De(item, await DeAsync(item.ModeloId, ct));

    /// <summary>Nulo quando o modelo não existe, foi excluído ou não está publicado.</summary>
    private async Task<CatalogoDoModelo?> CarregarAsync(Guid modeloId, CancellationToken ct)
    {
        var modelo = await banco.Modelos.AsNoTracking().SingleOrDefaultAsync(m => m.Id == modeloId && m.Publicado, ct);
        if (modelo is null) return null;

        var papel = await banco.Papeis.AsNoTracking().SingleAsync(p => p.Id == modelo.PapelId, ct);
        var partes = await banco.Partes.AsNoTracking().Where(p => p.ModeloId == modeloId).ToListAsync(ct);
        var parteIds = partes.Select(p => p.Id).ToList();
        var opcoes = await banco.Opcoes.AsNoTracking().Where(o => parteIds.Contains(o.ParteId)).ToListAsync(ct);
        var opcaoIds = opcoes.Select(o => o.Id).ToList();
        var areas = await banco.Areas.AsNoTracking().Where(a => parteIds.Contains(a.ParteId)).ToListAsync(ct);
        var incompatibilidades = await banco.Incompatibilidades.AsNoTracking().Where(i => opcaoIds.Contains(i.OpcaoAId)).ToListAsync(ct);
        var dependencias = await banco.Dependencias.AsNoTracking().Where(d => opcaoIds.Contains(d.OpcaoId)).ToListAsync(ct);
        var ficha = await banco.FichaItens.AsNoTracking()
            .Where(i => banco.Fichas.Any(f => f.Id == i.FichaId && f.ModeloId == modeloId && f.Vigente))
            .ToListAsync(ct);
        var areaIds = areas.Select(a => a.Id).ToList();
        var fontes = await banco.AreaFontes.AsNoTracking().Where(a => areaIds.Contains(a.AreaId))
            .Select(a => new FonteDaArea(a.AreaId, a.FonteId))
            .ToListAsync(ct);
        return new(modelo, papel, partes, opcoes, areas, incompatibilidades, dependencias, ficha, fontes);
    }
}
