using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>Leitura do modelo inteiro e o PUT das partes (com opções e áreas).</summary>
public static class ModeloEstrutura
{
    public static ValidationResult Falhas(string campo, IEnumerable<string> mensagens) =>
        new(mensagens.Select(m => new ValidationFailure(campo, m)).ToList());

    public static ValidationResult Falhas(IEnumerable<ErroCampo> erros) =>
        new(erros.Select(e => new ValidationFailure(e.Campo, e.Mensagem)).ToList());

    /// <summary>
    /// O modelo com tudo o que está ligado a ele. Em modo público só entram opções ativas e as combinações entre elas.
    /// Partes e opções seguem a ordem salva; combinações e fontes, a ordem dos ids.
    /// </summary>
    public static async Task<ModeloResposta> CarregarAsync(MaunzDbContext banco, Modelo modelo, bool publico, CancellationToken ct)
    {
        var partes = await banco.Partes.AsNoTracking().Where(p => p.ModeloId == modelo.Id).OrderBy(p => p.Ordem).ThenBy(p => p.Id).ToListAsync(ct);
        var parteIds = partes.Select(p => p.Id).ToList();
        var opcoes = await banco.Opcoes.AsNoTracking().Where(o => parteIds.Contains(o.ParteId)).OrderBy(o => o.Ordem).ThenBy(o => o.Id).ToListAsync(ct);
        var areas = await banco.Areas.AsNoTracking().Where(a => parteIds.Contains(a.ParteId)).ToListAsync(ct);
        var areaIds = areas.Select(a => a.Id).ToList();
        var fontes = (await banco.AreaFontes.AsNoTracking().Where(f => areaIds.Contains(f.AreaId)).OrderBy(f => f.FonteId).ToListAsync(ct)).ToLookup(f => f.AreaId, f => f.FonteId);
        var opcaoIds = opcoes.Select(o => o.Id).ToList();
        var incompatibilidades = await banco.Incompatibilidades.AsNoTracking().Where(i => opcaoIds.Contains(i.OpcaoAId)).OrderBy(i => i.OpcaoAId).ThenBy(i => i.OpcaoBId).ToListAsync(ct);
        var dependencias = await banco.Dependencias.AsNoTracking().Where(d => opcaoIds.Contains(d.OpcaoId)).OrderBy(d => d.OpcaoId).ThenBy(d => d.RequerOpcaoId).ToListAsync(ct);

        var papel = await banco.Papeis.AsNoTracking().Where(p => p.Id == modelo.PapelId)
            .Select(p => new PapelDoModelo(p.Id, p.Nome, p.Gramatura, p.EspessuraFolhaMm)).SingleAsync(ct);
        var fonteIds = fontes.SelectMany(f => f).Distinct().ToList();
        var nomes = await banco.Fontes.AsNoTracking().Where(f => fonteIds.Contains(f.Id)).OrderBy(f => f.Nome)
            .Select(f => new FonteResposta(f.Id, f.Nome, FonteResposta.Pasta + f.Arquivo)).ToListAsync(ct);

        if (publico) opcoes = opcoes.Where(o => o.Ativo).ToList();
        var visiveis = opcoes.Select(o => o.Id).ToHashSet();
        var porParte = opcoes.ToLookup(o => o.ParteId);
        var areaDaParte = areas.ToDictionary(a => a.ParteId);

        var respostaPartes = partes.Select(p => new ParteResposta(p.Id, p.Codigo, p.Nome, Estrutura.Texto(p.Permissao), p.Obrigatoria,
            porParte[p.Id].Select(o => new OpcaoResposta(o.Id, o.Nome, ParaJson(o.Valor), o.Acrescimo, o.Padrao, o.Ativo)).ToList(),
            areaDaParte.TryGetValue(p.Id, out var a)
                ? new AreaResposta(a.Id, Estrutura.Texto(a.Face), Estrutura.Texto(a.Tipo), a.XMm, a.YMm, a.LarguraMm, a.AlturaMm, a.PosicaoLivre, a.CorLivre,
                    a.QuantidadeMaxima, a.LimiteCaracteres, a.TamanhoMinMm, a.TamanhoMaxMm, fontes[a.Id].ToList())
                : null)).ToList();
        return ModeloResposta.De(modelo, respostaPartes,
            incompatibilidades.Where(i => visiveis.Contains(i.OpcaoAId) && visiveis.Contains(i.OpcaoBId)).Select(i => new IncompatibilidadeResposta(i.OpcaoAId, i.OpcaoBId, i.Mensagem)).ToList(),
            dependencias.Where(d => visiveis.Contains(d.OpcaoId) && visiveis.Contains(d.RequerOpcaoId)).Select(d => new DependenciaResposta(d.OpcaoId, d.RequerOpcaoId)).ToList(),
            papel, nomes);
    }

    private static JsonElement ParaJson(string texto)
    {
        using var doc = JsonDocument.Parse(texto);
        return doc.RootElement.Clone();
    }

    /// <summary>Tudo o que falta para publicar, a partir da estrutura completa (como o papeleiro a vê).</summary>
    public static IReadOnlyList<string> FaltasParaPublicar(ModeloResposta modelo) =>
        PublicacaoModelo.Faltas(modelo.Partes.Select(p =>
        {
            var ativas = p.Opcoes.Where(o => o.Ativo).ToList();
            var area = p.Area is null ? null : new AreaParaPublicar(Estrutura.LerEnum<TipoArea>(p.Area.Tipo)!.Value, p.Area.Fontes.Count);
            var semAparencia = ativas.Where(o => !ValorOpcao.Normalizar(p.Codigo, o.Valor, out _, out _)).Select(o => o.Nome).ToList();
            return new ParteParaPublicar(p.Nome, Estrutura.LerEnum<PermissaoParte>(p.Permissao)!.Value, ativas.Count, ativas.Any(o => o.Padrao), area, semAparencia);
        }).ToList());

    public static async Task<IResult> SubstituirPartes(Guid id, PartesEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<PartesEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? dados.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (validacao.Errors.Count > 0) return Respostas.Invalido(validacao);

        var modelo = await banco.Modelos.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (modelo is null) return Results.Problem(title: "Modelo não encontrado.", statusCode: StatusCodes.Status404NotFound);
        banco.Entry(modelo).Property(m => m.Versao).OriginalValue = versao!.Value;
        if (modelo.Versao != versao.Value) return Respostas.VersaoAntiga();

        var pedidas = dados.Partes!;
        await ConferirReferenciasAsync(banco, modelo, pedidas, validacao, ct);
        if (validacao.Errors.Count > 0) return Respostas.Invalido(validacao);

        // Tudo numa transação: se algo falhar (inclusive a regra de publicação), nada fica pela metade.
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        try
        {
            // A opção padrão é única por parte; zera antes para trocar a padrão sem esbarrar no índice.
            await banco.Opcoes.Where(o => banco.Partes.Any(p => p.Id == o.ParteId && p.ModeloId == id)).ExecuteUpdateAsync(s => s.SetProperty(o => o.Padrao, false), ct);

            var atuais = await Estado.CarregarAsync(banco, id, ct);
            ConferirIdsDoModelo(atuais, pedidas, validacao);
            var usadas = await OpcoesEmUsoAsync(banco, atuais, ct);
            ConferirRemocoes(atuais, usadas, pedidas, validacao);
            if (validacao.Errors.Count > 0) return Respostas.Invalido(validacao);

            var agora = relogio.GetUtcNow();
            // Primeiro o que sai, para um código ou nome liberado poder ser usado de novo na mesma chamada.
            AplicarRemocoes(banco, atuais, usadas, pedidas);
            await banco.SaveChangesAsync(ct);
            AplicarGravacoes(banco, atuais, modelo.Id, pedidas);
            modelo.EstruturaMudou(agora);
            await banco.SaveChangesAsync(ct);

            if (modelo.Publicado && FaltasParaPublicar(await CarregarAsync(banco, modelo, false, ct)) is { Count: > 0 } faltas)
                return Respostas.Invalido(Falhas("publicado", faltas.Select(f => $"O modelo está publicado e ficaria incompleto. {f}")));
            await transacao.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, "IX_parte_modelo_id_codigo"))
        {
            return Respostas.Duplicado("partes", "O mesmo código de parte aparece mais de uma vez.");
        }
        return Results.Ok(await CarregarAsync(banco, modelo, false, ct));
    }

    /// <summary>O que já está salvo do modelo, rastreado para a edição.</summary>
    private sealed record Estado(Dictionary<Guid, Parte> Partes, List<Opcao> Opcoes, Dictionary<Guid, AreaPersonalizavel> AreaPorParte, List<AreaFonte> Fontes)
    {
        public static async Task<Estado> CarregarAsync(MaunzDbContext banco, Guid modeloId, CancellationToken ct)
        {
            var partes = await banco.Partes.Where(p => p.ModeloId == modeloId).ToDictionaryAsync(p => p.Id, ct);
            var ids = partes.Keys.ToList();
            var opcoes = await banco.Opcoes.Where(o => ids.Contains(o.ParteId)).ToListAsync(ct);
            var areas = await banco.Areas.Where(a => ids.Contains(a.ParteId)).ToDictionaryAsync(a => a.ParteId, ct);
            var areaIds = areas.Values.Select(a => a.Id).ToList();
            return new(partes, opcoes, areas, await banco.AreaFontes.Where(f => areaIds.Contains(f.AreaId)).ToListAsync(ct));
        }
    }

    /// <summary>Fontes que existem e áreas que cabem na capa (422 no campo).</summary>
    private static async Task ConferirReferenciasAsync(MaunzDbContext banco, Modelo modelo, List<ParteEntrada> pedidas, ValidationResult validacao, CancellationToken ct)
    {
        var pedidasFontes = pedidas.SelectMany(p => p.Area?.Fontes ?? []).Distinct().ToList();
        var existentes = await banco.Fontes.Where(f => pedidasFontes.Contains(f.Id)).Select(f => f.Id).ToListAsync(ct);
        for (var i = 0; i < pedidas.Count; i++)
        {
            if (pedidas[i].Area is not { } a) continue;
            var fontes = a.Fontes ?? [];
            for (var f = 0; f < fontes.Count; f++)
                if (!existentes.Contains(fontes[f])) validacao.Errors.Add(new($"partes[{i}].area.fontes[{f}]", "Fonte não encontrada."));
            if (a.XMm + a.LarguraMm > modelo.LarguraCapaMm) validacao.Errors.Add(new($"partes[{i}].area.larguraMm", "A área passa da largura da capa."));
            if (a.YMm + a.AlturaMm > modelo.AlturaCapaMm) validacao.Errors.Add(new($"partes[{i}].area.alturaMm", "A área passa da altura da capa."));
        }
    }

    /// <summary>Id de parte ou de opção que veio precisa ser deste modelo (e a opção, da mesma parte).</summary>
    private static void ConferirIdsDoModelo(Estado atuais, List<ParteEntrada> pedidas, ValidationResult validacao)
    {
        for (var i = 0; i < pedidas.Count; i++)
        {
            if (pedidas[i].Id is { } parteId && !atuais.Partes.ContainsKey(parteId))
                validacao.Errors.Add(new($"partes[{i}].id", "Parte não encontrada neste modelo."));
            var opcoes = pedidas[i].Opcoes ?? [];
            for (var j = 0; j < opcoes.Count; j++)
                if (opcoes[j].Id is { } opcaoId && !atuais.Opcoes.Any(o => o.Id == opcaoId && o.ParteId == pedidas[i].Id))
                    validacao.Errors.Add(new($"partes[{i}].opcoes[{j}].id", "Opção não encontrada nesta parte."));
        }
    }

    /// <summary>Parte que sai leva as opções junto; se alguma já está numa ficha técnica ou num pedido, não pode sair (desative as opções).</summary>
    private static void ConferirRemocoes(Estado atuais, HashSet<Guid> usadas, List<ParteEntrada> pedidas, ValidationResult validacao)
    {
        var mantidas = pedidas.Where(p => p.Id is not null).Select(p => p.Id!.Value).ToHashSet();
        if (atuais.Opcoes.Any(o => !mantidas.Contains(o.ParteId) && usadas.Contains(o.Id)))
            validacao.Errors.Add(new("partes", "Uma parte que saiu tem opção usada numa ficha técnica ou num pedido. Mantenha a parte e desative as opções."));
    }

    /// <summary>Opções do modelo que já entraram numa ficha técnica ou num pedido.</summary>
    private static async Task<HashSet<Guid>> OpcoesEmUsoAsync(MaunzDbContext banco, Estado atuais, CancellationToken ct)
    {
        var ids = atuais.Opcoes.Select(o => o.Id).ToList();
        return (await banco.FichaItens.Where(f => f.OpcaoId != null && ids.Contains(f.OpcaoId.Value)).Select(f => f.OpcaoId!.Value)
            .Union(banco.ItemOpcoes.Where(i => ids.Contains(i.OpcaoId)).Select(i => i.OpcaoId))
            .ToListAsync(ct)).ToHashSet();
    }

    private static void AplicarRemocoes(MaunzDbContext banco, Estado atuais, HashSet<Guid> usadas, List<ParteEntrada> pedidas)
    {
        var mantidas = pedidas.Where(p => p.Id is not null).Select(p => p.Id!.Value).ToHashSet();
        banco.Partes.RemoveRange(atuais.Partes.Values.Where(p => !mantidas.Contains(p.Id)));

        var pedidasOpcoes = pedidas.SelectMany(p => p.Opcoes ?? []).Where(o => o.Id is not null).Select(o => o.Id!.Value).ToHashSet();
        foreach (var opcao in atuais.Opcoes.Where(o => mantidas.Contains(o.ParteId) && !pedidasOpcoes.Contains(o.Id)))
            Retirar(banco, opcao, usadas);

        foreach (var (parteId, area) in atuais.AreaPorParte.Where(x => mantidas.Contains(x.Key)))
            if (pedidas.Single(p => p.Id == parteId).Area is null) banco.Areas.Remove(area);
    }

    /// <summary>Opção que saiu da lista: apagada se nada a usa; desativada se já entrou numa ficha técnica ou num pedido.</summary>
    private static void Retirar(MaunzDbContext banco, Opcao opcao, HashSet<Guid> usadas)
    {
        if (usadas.Contains(opcao.Id)) opcao.Desativar();
        else banco.Opcoes.Remove(opcao);
    }

    private static void AplicarGravacoes(MaunzDbContext banco, Estado atuais, Guid modeloId, List<ParteEntrada> pedidas)
    {
        for (var i = 0; i < pedidas.Count; i++)
        {
            var p = pedidas[i];
            var parte = p.Id is { } existente ? atuais.Partes[existente] : null;
            if (parte is null) banco.Partes.Add(parte = new Parte(Guid.CreateVersion7(), modeloId, p.Codigo!, p.Nome!, p.LerPermissao(), p.Obrigatoria, (short)i));
            else parte.Atualizar(p.Codigo!, p.Nome!, p.LerPermissao(), p.Obrigatoria, (short)i);
            GravarOpcoes(banco, atuais, parte, p.Opcoes ?? []);
            GravarArea(banco, atuais, parte, p.Area);
        }
    }

    private static void GravarOpcoes(MaunzDbContext banco, Estado atuais, Parte parte, List<OpcaoEntrada> pedidas)
    {
        for (var j = 0; j < pedidas.Count; j++)
        {
            var o = pedidas[j];
            ValorOpcao.Normalizar(parte.Codigo, o.Valor!.Value, out var valor, out _); // o validador já recusou o que não serve
            if (o.Id is { } id) atuais.Opcoes.Single(x => x.Id == id).Atualizar(o.Nome!, valor, o.Acrescimo ?? 0m, o.Padrao, o.Ativo ?? true, (short)j);
            else banco.Opcoes.Add(new Opcao(Guid.CreateVersion7(), parte.Id, o.Nome!, valor, o.Acrescimo ?? 0m, o.Padrao, o.Ativo ?? true, (short)j));
        }
    }

    private static void GravarArea(MaunzDbContext banco, Estado atuais, Parte parte, AreaEntrada? pedida)
    {
        if (pedida is null) return;
        var face = Estrutura.LerEnum<FacePeca>(pedida.Face)!.Value;
        var tipo = Estrutura.LerEnum<TipoArea>(pedida.Tipo)!.Value;
        var quantidade = pedida.QuantidadeMaxima ?? 10;
        if (atuais.AreaPorParte.TryGetValue(parte.Id, out var area))
            area.Atualizar(face, tipo, pedida.XMm!.Value, pedida.YMm!.Value, pedida.LarguraMm!.Value, pedida.AlturaMm!.Value, pedida.PosicaoLivre, pedida.CorLivre,
                quantidade, pedida.LimiteCaracteres, pedida.TamanhoMinMm, pedida.TamanhoMaxMm);
        else
            banco.Areas.Add(area = new AreaPersonalizavel(Guid.CreateVersion7(), parte.Id, face, tipo, pedida.XMm!.Value, pedida.YMm!.Value, pedida.LarguraMm!.Value, pedida.AlturaMm!.Value,
                pedida.PosicaoLivre, pedida.CorLivre, quantidade, pedida.LimiteCaracteres, pedida.TamanhoMinMm, pedida.TamanhoMaxMm));

        var desejadas = (pedida.Fontes ?? []).ToHashSet();
        var presentes = atuais.Fontes.Where(f => f.AreaId == area.Id).ToList();
        banco.AreaFontes.RemoveRange(presentes.Where(f => !desejadas.Contains(f.FonteId)));
        foreach (var fonteId in desejadas.Where(d => presentes.All(f => f.FonteId != d)))
            banco.AreaFontes.Add(new AreaFonte(area.Id, fonteId));
    }
}
