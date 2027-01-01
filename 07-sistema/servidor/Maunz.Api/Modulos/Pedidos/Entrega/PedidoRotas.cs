using System.Text.Json;
using FluentValidation;
using FluentValidation.Results;
using Maunz.Api.Infra.Seguranca;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pedidos.Aplicacao;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Relatorios.Entrega;
using Maunz.Api.Modulos.Usuarios.Entrega;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Pedidos.Entrega;

/// <summary>
/// Lista, rascunho com itens e preço calculado aqui, e apagar só rascunho. O papeleiro lança o pedido de qualquer cliente;
/// o cliente vê e mexe só nos próprios.
/// </summary>
public sealed class PedidoRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/pedidos")
            .WithTags("Pedidos")
            .RequireAuthorization("cliente_ou_papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .AddEndpointFilter<DonoDoPedidoFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapGet("/", Listar)
            .WithName("ListarPedidos")
            .WithSummary("Pedidos do mais novo para o mais antigo (q busca pelo número ou pelo nome do cliente; situacao filtra por uma situação; de e ate, pela data de criação no dia da papelaria; recorte é o do painel: com_solicitacao, vendidos_no_mes ou entregues_no_mes; tamanho até 100). O cliente vê só os próprios.")
            .Produces<ListaPaginada<PedidoResumo>>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapPost("/", Criar)
            .RequireRateLimiting(LimitesDeTaxa.Pedidos)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName("CriarPedido")
            .WithSummary("Cria o rascunho, com ou sem itens. O cliente cria sempre para si (clienteId e canal são ignorados).")
            .Produces<PedidoResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapGet("/{id:guid}", Obter)
            .WithName("ObterPedido")
            .WithSummary("O pedido com os itens e as escolhas da versão vigente.")
            .Produces<PedidoResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapPut("/{id:guid}/itens", SubstituirItens)
            .WithName("SubstituirItensDoPedido")
            .WithSummary("Troca os itens do rascunho; o preço é calculado pelo servidor. Exige a versão atual (If-Match ou campo versao).")
            .Produces<PedidoResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapDelete("/{id:guid}", Apagar)
            .WithName("ApagarPedido")
            .WithSummary("Apaga um rascunho nunca enviado; repetir também devolve 204. Pedido já enviado devolve 409.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    internal static string Texto<T>(T valor) where T : struct, Enum => JsonNamingPolicy.SnakeCaseLower.ConvertName(valor.ToString());

    internal static IResult NaoEncontrado() => Results.Problem(title: "Pedido não encontrado.", statusCode: StatusCodes.Status404NotFound);

    private static async Task<IResult> Listar(MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct, string? q = null, int? pagina = null,
        int? tamanho = null, string? situacao = null, string? de = null, string? ate = null, string? recorte = null)
    {
        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        // O nome continua aparecendo mesmo que o cliente tenha sido excluído depois.
        var consulta = from p in banco.Pedidos.AsNoTracking()
                       join c in banco.Clientes.IgnoreQueryFilters() on p.ClienteId equals c.Id
                       join v in banco.PedidoVersoes on p.VersaoVigenteId equals (Guid?)v.Id
                       select new { p, c.Nome, v.Total, v.Ajuste };
        if (!usuario.Papeleiro) consulta = consulta.Where(x => x.p.ClienteId == usuario.ClienteId);
        if (Normalizacao.TextoOuNulo(situacao) is { } filtro)
        {
            var status = Enum.GetValues<StatusPedido>().Where(s => Texto(s) == filtro).Cast<StatusPedido?>().FirstOrDefault();
            if (status is null) return PedidoFluxoRotas.Campo("situacao", "Situação desconhecida.");
            consulta = consulta.Where(x => x.p.Status == status);
        }
        if (Normalizacao.TextoOuNulo(recorte) is { } doPainel)
        {
            if (await PainelRotas.PedidosDoRecorteAsync(banco, relogio, doPainel, ct) is not { } ids)
                return PedidoFluxoRotas.Campo("recorte", "Recorte desconhecido.");
            consulta = consulta.Where(x => ids.Contains(x.p.Id));
        }
        if (de is not null || ate is not null)
        {
            var zona = TimeZoneInfo.FindSystemTimeZoneById(await banco.Papelarias.Select(p => p.Fuso).SingleAsync(ct));
            if (!AdminRotas.LerData(de, zona, fimDoDia: false, out var inicio)) return PedidoFluxoRotas.Campo("de", "Data inválida (ISO 8601).");
            if (!AdminRotas.LerData(ate, zona, fimDoDia: true, out var fim)) return PedidoFluxoRotas.Campo("ate", "Data inválida (ISO 8601).");
            if (inicio > fim) return PedidoFluxoRotas.Campo("ate", "O fim é antes do começo.");
            if (inicio is { } desde) consulta = consulta.Where(x => x.p.CriadoEm >= desde);
            if (fim is { } ateQuando) consulta = consulta.Where(x => x.p.CriadoEm <= ateQuando);
        }
        if (Normalizacao.TextoOuNulo(q) is { } busca)
        {
            var padrao = Respostas.Contem(busca);
            int? pedido = int.TryParse(busca.TrimStart('#'), out var n) ? n : null;
            consulta = consulta.Where(x => EF.Functions.ILike(x.Nome, padrao, "\\") || x.p.Numero == pedido);
        }

        var total = await consulta.CountAsync(ct);
        var itens = await consulta.OrderByDescending(x => x.p.Numero).Skip((numero - 1) * itensPorPagina).Take(itensPorPagina).ToListAsync(ct);
        var rascunhos = itens.Where(x => x.p.Status == StatusPedido.Rascunho).Select(x => x.p.VersaoVigenteId!.Value).ToList();
        var pecas = (await banco.Itens.AsNoTracking().Include(i => i.Opcoes).Where(i => rascunhos.Contains(i.VersaoId)).ToListAsync(ct)).ToLookup(i => i.VersaoId);
        var devolucoes = await DevolucoesAsync(banco, [.. itens.Where(x => x.p.Status == StatusPedido.Rascunho).Select(x => x.p.Id)], ct);
        var catalogo = new CatalogoDosItens(banco);
        var resumos = new List<PedidoResumo>();
        foreach (var x in itens)
        {
            var valor = x.Total;
            if (x.p.Status == StatusPedido.Rascunho) // o rascunho segue o catálogo de agora, como na tela dele
            {
                var avaliados = new List<(AvaliacaoDoItem, int)>();
                foreach (var peca in pecas[x.p.VersaoVigenteId!.Value]) avaliados.Add((await catalogo.AvaliarAsync(peca, ct), peca.Quantidade));
                valor = AvaliacaoDoItem.Total(avaliados, x.Ajuste);
            }
            resumos.Add(new(x.p.Id, x.p.Numero, x.p.ClienteId, x.Nome, Texto(x.p.Status), valor, x.p.CriadoEm, devolucoes.GetValueOrDefault(x.p.Id)));
        }
        return Results.Ok(new ListaPaginada<PedidoResumo>(resumos, total, numero, itensPorPagina));
    }

    /// <summary>O comentário da última devolução de cada pedido que já foi devolvido.</summary>
    private static async Task<Dictionary<Guid, string?>> DevolucoesAsync(MaunzDbContext banco, List<Guid> pedidos, CancellationToken ct) =>
        (await banco.Historicos.AsNoTracking()
            .Where(h => pedidos.Contains(h.PedidoId) && h.De != null && h.Para == StatusPedido.Rascunho)
            .OrderBy(h => h.CriadoEm).ToListAsync(ct))
        .GroupBy(h => h.PedidoId).ToDictionary(g => g.Key, g => g.Last().Observacao);

    internal static async Task<PedidoResposta?> CarregarAsync(MaunzDbContext banco, Guid id, CancellationToken ct)
    {
        var pedido = await banco.Pedidos.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id, ct);
        if (pedido is null) return null;

        var cliente = await banco.Clientes.IgnoreQueryFilters().Where(c => c.Id == pedido.ClienteId).Select(c => c.Nome).SingleAsync(ct);
        var versao = await banco.PedidoVersoes.AsNoTracking().Include(v => v.Itens).ThenInclude(i => i.Opcoes).SingleAsync(v => v.Id == pedido.VersaoVigenteId, ct);
        var catalogo = new CatalogoDosItens(banco);
        var rascunho = pedido.Status == StatusPedido.Rascunho;
        var fotos = versao.Itens.SelectMany(i => PersonalizacaoGravada.Ler(i.Personalizacao).ArquivoIds()).Distinct().ToList();
        var removidas = await banco.Arquivos.Where(a => fotos.Contains(a.Id) && a.ExcluidoEm != null).Select(a => a.Id).ToListAsync(ct);
        var itens = new List<ItemResposta>();
        var avaliados = new List<(AvaliacaoDoItem, int)>();
        foreach (var item in versao.Itens.OrderBy(i => i.Sequencia))
        {
            var agora = rascunho ? await catalogo.AvaliarAsync(item, ct) : null;
            if (agora is not null) avaliados.Add((agora, item.Quantidade));
            itens.Add(ItemResposta.De(item, agora, removidas));
        }
        var total = rascunho ? AvaliacaoDoItem.Total(avaliados, versao.Ajuste) : versao.Total;
        var devolucao = rascunho ? (await DevolucoesAsync(banco, [id], ct)).GetValueOrDefault(id) : null;
        return new(pedido.Id, pedido.Numero, pedido.ClienteId, cliente, Texto(pedido.Status), Texto(pedido.Canal), total, pedido.CriadoEm, pedido.Versao, itens,
            Devolucao: devolucao);
    }

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, CancellationToken ct) =>
        await CarregarAsync(banco, id, ct) is { } pedido ? Results.Ok(pedido) : NaoEncontrado();

    private static async Task<IResult> Criar(PedidoEntrada corpo, IValidator<PedidoEntrada> validador, IValidator<ItensEntrada> validadorDosItens,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        if (!usuario.Papeleiro)
        {
            if (usuario.ClienteId is null)
                return Results.Problem(title: "Confirme seu e-mail para fazer pedidos.", statusCode: StatusCodes.Status403Forbidden);
            corpo = corpo with { ClienteId = usuario.ClienteId, Canal = "site" };
        }
        else if (corpo.Canal == "site") corpo = corpo with { Canal = "" }; // "site" é só do próprio cliente

        var validacao = await validador.ValidateAsync(corpo, ct);
        if (validacao.IsValid && !await banco.Clientes.IgnoreQueryFilters().AnyAsync(c => c.Id == corpo.ClienteId && (c.ExcluidoEm == null || !usuario.Papeleiro), ct))
            validacao.Errors.Add(new("clienteId", "Cliente não encontrado."));
        if (corpo.Itens is not null) validacao.Errors.AddRange((await validadorDosItens.ValidateAsync(new ItensEntrada(corpo.Itens), ct)).Errors);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        // CA97: a montagem feita antes do login chega junto; item inválido não cria nada.
        var fotos = new FotosDoPedido(banco, usuario, corpo.ClienteId!.Value, null);
        var itens = await MontarAsync(banco, fotos, corpo.Itens ?? [], [], validacao, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var agora = relogio.GetUtcNow();
        var canal = corpo.Canal switch { "site" => CanalPedido.Site, "whatsapp" => CanalPedido.Whatsapp, _ => CanalPedido.Balcao };
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (!await fotos.SegurarAsync(ct)) return FotoApagada(validacao);
        var pedido = new Pedido(corpo.ClienteId!.Value, canal, usuario.Id, agora);
        banco.AddRange(pedido, pedido.HistoricoDaCriacao());
        await banco.SaveChangesAsync(ct);
        // A versão vigente só pode ser apontada depois de gravada (ver Pedido).
        var versao = PedidoVersao.Montar(pedido.Id, 1, usuario.Id!.Value, 0m, itens, agora)!;
        if (versao.Total >= 10_000_000_000m)
        {
            validacao.Errors.Add(new("itens", "O total do pedido ficou fora do limite."));
            return Respostas.Invalido(validacao);
        }
        banco.Add(versao);
        await banco.SaveChangesAsync(ct);
        pedido.ApontarVersao(versao.Id, agora);
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);

        return Results.Created($"/api/v1/pedidos/{pedido.Id}", await CarregarAsync(banco, pedido.Id, ct));
    }

    private static async Task<IResult> SubstituirItens(Guid id, ItensEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<ItensEntrada> validador, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = await validador.ValidateAsync(corpo, ct);
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        var pedido = await banco.Pedidos.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (pedido is null) return NaoEncontrado();
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();
        if (pedido.Status != StatusPedido.Rascunho)
            return Results.Problem(title: "Só rascunho pode ter os itens trocados.", statusCode: StatusCodes.Status409Conflict);

        var gravados = await banco.Itens.AsNoTracking().Include(i => i.Opcoes).Where(i => i.VersaoId == pedido.VersaoVigenteId).ToDictionaryAsync(i => i.Id, ct);
        var fotos = new FotosDoPedido(banco, usuario, pedido.ClienteId, id);
        var itens = await MontarAsync(banco, fotos, corpo.Itens!, gravados, validacao, ct);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        // O pedido vai primeiro: trava a linha, e quem chegar junto com a mesma versão recebe 409 antes de mexer nos itens.
        pedido.ItensMudaram(relogio.GetUtcNow());
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        if (!await fotos.SegurarAsync(ct)) return FotoApagada(validacao);
        var vigente = await banco.PedidoVersoes.Include(v => v.Itens).ThenInclude(i => i.Opcoes).SingleAsync(v => v.Id == pedido.VersaoVigenteId, ct);
        banco.Itens.RemoveRange(vigente.Itens);
        banco.Itens.AddRange(itens); // o id já vem preenchido: sem o Add, o EF tomaria o item como já gravado
        if (!vigente.SubstituirItens(itens) || vigente.Total >= 10_000_000_000m)
        {
            validacao.Errors.Add(new("itens", "O total do pedido ficou fora do limite."));
            return Respostas.Invalido(validacao);
        }
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);

        return Results.Ok(await CarregarAsync(banco, id, ct));
    }

    private static IResult FotoApagada(ValidationResult validacao)
    {
        validacao.Errors.Add(new("itens", "Uma das fotos não está mais disponível. Envie de novo."));
        return Respostas.Invalido(validacao);
    }

    /// <summary>Monta cada peça com o catálogo de agora; o que não der vira erro em <c>itens[n]</c>.</summary>
    internal static async Task<List<ItemVersao>> MontarAsync(MaunzDbContext banco, FotosDoPedido fotos, List<ItemEntrada> pedidos, Dictionary<Guid, ItemVersao> gravados,
        ValidationResult validacao, CancellationToken ct, bool manterIguais = false)
    {
        var catalogos = new CatalogoDosItens(banco);
        var itens = new List<ItemVersao>();
        for (var i = 0; i < pedidos.Count; i++)
        {
            var pedida = pedidos[i];
            var sequencia = (short)(i + 1);
            var gravado = pedida.Id is { } id ? gravados.GetValueOrDefault(id) : null;
            // Sem "fundos" no corpo, a foto gravada fica; para tirar, vem vazio ou com a face nula.
            var personalizacao = PersonalizacaoDaApi.Gravada(pedida.Personalizacao);
            var mantida = gravado is not null && pedida.Personalizacao?.Fundos is null;
            if (mantida) personalizacao = personalizacao with { Fundos = PersonalizacaoGravada.Ler(gravado!.Personalizacao).Fundos };
            // O mesmo para os textos: sem "itens" ficam os gravados; lista vazia apaga.
            var textosMantidos = gravado is not null && pedida.Personalizacao?.Itens is null;
            if (textosMantidos) personalizacao = personalizacao with { Itens = PersonalizacaoGravada.Ler(gravado!.Personalizacao).Itens };
            if (gravado is not null && await FicaComoEstaAsync(catalogos, gravado, pedida, personalizacao, manterIguais, ct))
            {
                itens.Add(gravado.Repetir(sequencia));
                continue;
            }
            var catalogo = await catalogos.DeAsync(pedida.ModeloId!.Value, ct);
            if (catalogo is null)
            {
                validacao.Errors.Add(new($"itens[{i}].modeloId", "Este modelo não está disponível no catálogo."));
                continue;
            }
            // Trocou de modelo: o que foi mantido só segue nas faces que o novo aceita.
            if ((mantida || textosMantidos) && gravado!.ModeloId != pedida.ModeloId)
            {
                var aceito = personalizacao.SoNasFaces((face, tipo) => catalogo.Areas.Any(a => a.Face == face && a.Tipo == tipo));
                if (mantida) personalizacao = personalizacao with { Fundos = aceito.Fundos };
                if (textosMantidos) personalizacao = personalizacao with { Itens = aceito.Itens };
            }
            foreach (var erro in await fotos.ConferirAsync(personalizacao, ct)) validacao.Errors.Add(new($"itens[{i}].{erro.Campo}", erro.Mensagem));
            var (item, erros) = MontagemItem.Montar(catalogo, sequencia, (short)pedida.Quantidade!.Value, pedida.Opcoes ?? [],
                personalizacao.Escrever());
            if (item is not null) itens.Add(item);
            foreach (var erro in erros) validacao.Errors.Add(new($"itens[{i}].{erro.Campo}", erro.Mensagem));
        }
        return itens;
    }

    /// <summary>
    /// Item que veio sem mudança fica com a cópia e o preço que tinha quando já não vale, para não travar o resto do rascunho
    /// (senão, com dois itens assim, não daria nem para remover um), e sempre na alteração de pedido fechado.
    /// </summary>
    private static async Task<bool> FicaComoEstaAsync(CatalogoDosItens catalogos, ItemVersao gravado, ItemEntrada pedida,
        PersonalizacaoGravada personalizacao, bool manterIguais, CancellationToken ct)
    {
        var agora = await catalogos.AvaliarAsync(gravado, ct);
        return (manterIguais || agora.Motivo is not null)
            && pedida.ModeloId == gravado.ModeloId
            && pedida.Quantidade == gravado.Quantidade
            && (pedida.Opcoes ?? []).Where(o => !agora.Fixas.Contains(o)).ToHashSet().SetEquals(gravado.Opcoes.Select(o => o.OpcaoId).Where(o => !agora.Fixas.Contains(o)))
            && personalizacao.SemTextosVazios().MesmoConteudo(PersonalizacaoGravada.Ler(gravado.Personalizacao));
    }

    private static async Task<IResult> Apagar(Guid id, MaunzDbContext banco, CancellationToken ct)
    {
        var pedido = await banco.Pedidos.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (pedido is null) return Results.NoContent(); // já apagado (ou nunca existiu): repetir é seguro

        // Pedido devolvido volta a rascunho, mas o histórico mostra que já foi enviado.
        if (pedido.Status != StatusPedido.Rascunho || await banco.Historicos.AnyAsync(h => h.PedidoId == id && h.De != null, ct))
            return Results.Problem(title: "Só rascunho pode ser apagado. Este pedido já foi enviado.", statusCode: StatusCodes.Status409Conflict);

        banco.Pedidos.Remove(pedido);
        try
        {
            await banco.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        return Results.NoContent();
    }
}
