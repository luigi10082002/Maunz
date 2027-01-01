using FluentValidation.Results;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Compras.Entrega;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Receber.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using static Maunz.Api.Modulos.Pedidos.Entrega.PedidoFluxoRotas;

namespace Maunz.Api.Modulos.Pedidos.Entrega;

/// <summary>
/// Alteração e cancelamento depois do fechamento, e comentários. Toda mudança trava a linha do pedido, sobe a versão dele
/// e grava os avisos (outbox) na mesma transação.
/// </summary>
public sealed class PedidoSolicitacaoRotas : IRotas
{
    public const int MaximoDoTexto = 1000;
    public const int MaximoDeAnexos = 10;

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        // Os dois grupos "doCliente" aceitam o dono do pedido (o dos outros responde 404); a resposta é só da papelaria.
        var doCliente = Grupo(rotas, "/api/v1/pedidos/{id:guid}", "cliente_ou_papeleiro").AddEndpointFilter<DonoDoPedidoFiltro>();
        var daSolicitacaoDoCliente = Grupo(rotas, "/api/v1/solicitacoes/{id:guid}", "cliente_ou_papeleiro").AddEndpointFilter<DonoDaSolicitacaoFiltro>();
        var daPapelaria = Grupo(rotas, "/api/v1/solicitacoes/{id:guid}", "papeleiro");

        doCliente.MapPost("/cancelamento", Cancelar)
            .WithName("CancelarPedido")
            .WithSummary("Antes do fechamento cancela na hora; depois abre uma solicitação (ou cancela, com direto). Motivo obrigatório.")
            .Produces<CancelamentoResposta>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        doCliente.MapPost("/solicitacoes", Solicitar)
            .WithName("SolicitarAlteracao")
            .WithSummary("Pede uma alteração no pedido fechado. Só uma solicitação aberta por vez.")
            .Produces<SolicitacaoResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        doCliente.MapGet("/solicitacoes", Listar)
            .WithName("ListarSolicitacoes")
            .WithSummary("Solicitações do pedido, da mais nova para a mais antiga.")
            .Produces<IReadOnlyList<SolicitacaoResposta>>();

        doCliente.MapPost("/comentarios", Comentar)
            .WithName("ComentarPedido")
            .WithSummary("Comenta o pedido.")
            .Produces<ComentarioResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        doCliente.MapGet("/comentarios", Comentarios)
            .WithName("ListarComentarios")
            .WithSummary("A conversa do pedido, do mais antigo para o mais novo.")
            .Produces<IReadOnlyList<ComentarioResposta>>();

        daPapelaria.MapPost("/resposta", Responder)
            .WithName("ResponderSolicitacao")
            .WithSummary("Aceita ou nega. Aceite de alteração com preço ou prazo novos espera o cliente.")
            .Produces<SolicitacaoResposta>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        daSolicitacaoDoCliente.MapPost("/confirmacao", Confirmar)
            .WithName("ConfirmarSolicitacao")
            .WithSummary("O cliente confirma ou recusa a proposta. Só a confirmação muda o pedido.")
            .Produces<SolicitacaoResposta>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        daSolicitacaoDoCliente.MapDelete("/", Retirar)
            .WithName("RetirarSolicitacao")
            .WithSummary("Retira a solicitação ainda sem resposta (If-Match ou ?versao=). Repetir devolve 204.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static RouteGroupBuilder Grupo(IEndpointRouteBuilder rotas, string prefixo, string politica) => rotas.MapGroup(prefixo)
        .WithTags("Pedidos")
        .RequireAuthorization(politica)
        .AddEndpointFilter<UsuarioAtualFiltro>()
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound);

    private static IResult SolicitacaoNaoEncontrada() => Results.Problem(title: "Solicitação não encontrada.", statusCode: StatusCodes.Status404NotFound);

    private static bool Fechado(Pedido p) => p.Status is StatusPedido.AguardandoSinal or StatusPedido.SinalPago;

    internal static Task<bool> TemAbertaAsync(MaunzDbContext banco, Guid pedidoId, CancellationToken ct) =>
        Abertas(banco).AnyAsync(s => s.PedidoId == pedidoId, ct);

    /// <summary>As que esperam o papeleiro ou o cliente (também usada no painel).</summary>
    internal static IQueryable<Solicitacao> Abertas(MaunzDbContext banco) =>
        banco.Solicitacoes.Where(s => s.Status == StatusSolicitacao.Pendente || s.Status == StatusSolicitacao.AguardandoCliente);

    private static void ValidarVersao(ValidationResult validacao, int? versao)
    {
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
    }

    /// <summary>Texto obrigatório (ou não) e dentro do limite.</summary>
    private static string? ValidarTexto(ValidationResult validacao, string campo, string? valor, string? obrigatorio)
    {
        var texto = Normalizacao.TextoOuNulo(valor);
        if (texto is null && obrigatorio is not null) validacao.Errors.Add(new(campo, obrigatorio));
        else if (texto?.Length > MaximoDoTexto) validacao.Errors.Add(new(campo, $"O texto passa de {MaximoDoTexto} letras."));
        return texto;
    }

    private static async Task<List<SolicitacaoResposta>> LerAsync(MaunzDbContext banco, Guid pedidoId, UsuarioAtual usuario, CancellationToken ct)
    {
        bool? alerta = usuario.Papeleiro ? await ComprasDoPedido.HouveAsync(banco, pedidoId, ct) : null;
        var linhas = await (from s in banco.Solicitacoes.AsNoTracking()
                            join p in banco.Pedidos on s.PedidoId equals p.Id
                            join atual in banco.PedidoVersoes on p.VersaoVigenteId equals (Guid?)atual.Id
                            join proposta in banco.PedidoVersoes on s.VersaoPropostaId equals (Guid?)proposta.Id into propostas
                            from proposta in propostas.DefaultIfEmpty()
                            where s.PedidoId == pedidoId
                            orderby s.CriadoEm descending, s.Id descending
                            select new { S = s, p.Versao, Atual = atual.Total, Novo = (decimal?)proposta.Total }).ToListAsync(ct);
        var ids = linhas.Select(x => x.S.Id).ToList();
        var anexos = (await banco.SolicitacaoArquivos.AsNoTracking().Where(a => ids.Contains(a.SolicitacaoId)).ToListAsync(ct))
            .ToLookup(a => a.SolicitacaoId, a => a.ArquivoId);
        var propostos = await PropostosAsync(banco, linhas.Where(x => x.S.Status == StatusSolicitacao.AguardandoCliente).Select(x => x.S.VersaoPropostaId!.Value).ToList(), ct);
        return [.. linhas.Select(x => new SolicitacaoResposta(x.S.Id, x.S.PedidoId, PedidoRotas.Texto(x.S.Tipo), PedidoRotas.Texto(x.S.Status), x.S.Descricao,
            x.Atual, x.Novo, x.S.NovaEntrega, x.S.Resposta, x.S.CriadoEm, x.S.RespondidoEm, x.Versao, anexos[x.S.Id].ToList(), alerta,
            x.S.VersaoPropostaId is { } v ? propostos.GetValueOrDefault(v) : null))];
    }

    /// <summary>Os itens de cada versão proposta, para o antes e depois (CA238). Sem custo nem consumo.</summary>
    private static async Task<Dictionary<Guid, List<ItemResposta>>> PropostosAsync(MaunzDbContext banco, List<Guid> versoes, CancellationToken ct)
    {
        if (versoes.Count == 0) return [];
        var propostas = await banco.PedidoVersoes.AsNoTracking().Include(v => v.Itens).ThenInclude(i => i.Opcoes)
            .Where(v => versoes.Contains(v.Id)).ToListAsync(ct);
        var fotos = propostas.SelectMany(v => v.Itens).SelectMany(i => PersonalizacaoGravada.Ler(i.Personalizacao).ArquivoIds()).Distinct().ToList();
        var removidas = await banco.Arquivos.Where(a => fotos.Contains(a.Id) && a.ExcluidoEm != null).Select(a => a.Id).ToListAsync(ct);
        return propostas.ToDictionary(v => v.Id, v => v.Itens.OrderBy(i => i.Sequencia).Select(i => ItemResposta.De(i, null, removidas)).ToList());
    }

    private static async Task<SolicitacaoResposta> UmaAsync(MaunzDbContext banco, Solicitacao s, UsuarioAtual usuario, CancellationToken ct) =>
        (await LerAsync(banco, s.PedidoId, usuario, ct)).Single(x => x.Id == s.Id);

    private static async Task<IResult> Listar(Guid id, MaunzDbContext banco, UsuarioAtual usuario, CancellationToken ct) =>
        await banco.Pedidos.AnyAsync(p => p.Id == id, ct) ? Results.Ok(await LerAsync(banco, id, usuario, ct)) : PedidoRotas.NaoEncontrado();

    private static async Task<Solicitacao> AbrirAsync(MaunzDbContext banco, Pedido pedido, TipoSolicitacao tipo, string descricao,
        Guid? usuarioId, DateTimeOffset agora, CancellationToken ct)
    {
        var solicitacao = new Solicitacao(pedido.Id, pedido.VersaoVigenteId!.Value, tipo, descricao, agora);
        banco.Add(solicitacao);
        pedido.SolicitacaoMudou(usuarioId, agora);
        await AvisarPapelariaAsync(banco, pedido, "solicitacao_criada", agora, ct);
        return solicitacao;
    }

    private static async Task<IResult> Solicitar(Guid id, SolicitacaoEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        ValidarVersao(validacao, versao);
        var descricao = ValidarTexto(validacao, "descricao", corpo.Descricao, "Descreva a alteração.");
        var anexos = (corpo.Arquivos ?? []).Distinct().ToList();
        if (anexos.Count > MaximoDeAnexos) validacao.Errors.Add(new("arquivos", $"A solicitação leva até {MaximoDeAnexos} imagens."));
        else if (await banco.Arquivos.CountAsync(a => anexos.Contains(a.Id) && a.UsuarioId == usuario.Id && a.ExcluidoEm == null, ct) != anexos.Count)
            validacao.Errors.Add(new("arquivos", "Imagem não encontrada."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        if (await TemAbertaAsync(banco, id, ct)) return Recusado("Já há uma solicitação aberta neste pedido.");
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();
        if (!Fechado(pedido)) return Recusado("Só pedido fechado e fora da produção aceita solicitação.");
        if (!await FotosDoPedido.SegurarAsync(banco, anexos, ct))
        {
            validacao.Errors.Add(new("arquivos", "Imagem não encontrada."));
            return Respostas.Invalido(validacao);
        }

        var solicitacao = await AbrirAsync(banco, pedido, TipoSolicitacao.Alteracao, descricao!, usuario.Id, relogio.GetUtcNow(), ct);
        banco.AddRange(anexos.Select(a => new SolicitacaoArquivo(solicitacao.Id, a)));
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Created($"/api/v1/pedidos/{id}/solicitacoes", await UmaAsync(banco, solicitacao, usuario, ct));
    }

    private static async Task<IResult> Cancelar(Guid id, CancelamentoEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        ValidarVersao(validacao, versao);
        var motivo = ValidarTexto(validacao, "motivo", corpo.Motivo, "Informe o motivo do cancelamento.");
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        if (corpo.Direto && !usuario.Papeleiro)
            return Results.Problem(title: "Só a papelaria cancela direto um pedido fechado.", statusCode: StatusCodes.Status403Forbidden);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        // Já cancelado: devolve o pedido como está, sem gravar nada.
        if (pedido.Status == StatusPedido.Cancelado)
            return Results.Ok(new CancelamentoResposta((await PedidoRotas.CarregarAsync(banco, id, ct))!, null));
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();

        var agora = relogio.GetUtcNow();
        Solicitacao? solicitacao = null;
        if (Fechado(pedido) && !corpo.Direto)
        {
            if (await TemAbertaAsync(banco, id, ct)) return Recusado("Já há uma solicitação aberta neste pedido.");
            solicitacao = await AbrirAsync(banco, pedido, TipoSolicitacao.Cancelamento, motivo!, usuario.Id, agora, ct);
        }
        else if (await CancelarPedidoAsync(banco, pedido, motivo!, usuario, agora, ct) is { } recusa) return Recusado(recusa);

        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Ok(new CancelamentoResposta((await PedidoRotas.CarregarAsync(banco, id, ct))!,
            solicitacao is null ? null : await UmaAsync(banco, solicitacao, usuario, ct)));
    }

    /// <summary>Cancela o pedido, as cobranças em aberto (CA96) e a solicitação que tiver ficado sem sentido. Devolve a recusa.</summary>
    private static async Task<string?> CancelarPedidoAsync(MaunzDbContext banco, Pedido pedido, string motivo, UsuarioAtual usuario,
        DateTimeOffset agora, CancellationToken ct)
    {
        var usuarioId = usuario.Id;
        var (historico, recusa) = pedido.MudarSituacao(StatusPedido.Cancelado, usuario.Lado(), new(Motivo: motivo), usuarioId, agora);
        if (recusa is not null) return recusa;
        banco.Add(historico!);
        var abertas = await banco.Solicitacoes.Where(s => s.PedidoId == pedido.Id
            && (s.Status == StatusSolicitacao.Pendente || s.Status == StatusSolicitacao.AguardandoCliente)).ToListAsync(ct);
        foreach (var aberta in abertas.Where(s => s.Aberta)) aberta.Retirar();
        var cobrancas = await banco.ContasReceber.Where(c => c.PedidoId == pedido.Id && c.CanceladaEm == null).ToListAsync(ct);
        foreach (var cobranca in cobrancas) cobranca.Cancelar(usuarioId, agora);
        // Avisa o outro lado.
        if (usuario.Papeleiro) await AvisarClienteAsync(banco, pedido, "pedido_cancelado", agora, ct);
        else await AvisarPapelariaAsync(banco, pedido, "pedido_cancelado", agora, ct);
        return null;
    }

    /// <summary>A solicitação lida depois de travar o pedido dela: quem chegar junto espera e vê a resposta gravada.</summary>
    private static async Task<(Solicitacao, Pedido)?> TravarSolicitacaoAsync(MaunzDbContext banco, Guid id, CancellationToken ct)
    {
        var pedidoId = await banco.Solicitacoes.Where(s => s.Id == id).Select(s => (Guid?)s.PedidoId).SingleOrDefaultAsync(ct);
        if (pedidoId is null) return null;
        var pedido = (await TravarAsync(banco, pedidoId.Value, ct))!;
        return (await banco.Solicitacoes.SingleAsync(s => s.Id == id, ct), pedido);
    }

    private static async Task<IResult> Responder(Guid id, RespostaEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        ValidarVersao(validacao, versao);
        var negar = corpo.Decisao == "negar";
        if (!negar && corpo.Decisao != "aceitar") validacao.Errors.Add(new("decisao", "A decisão é aceitar ou negar."));
        var texto = ValidarTexto(validacao, "resposta", corpo.Resposta, negar ? "Informe o motivo da negativa." : null);
        if (corpo.NovoTotal is < 0 or >= 10_000_000_000m) validacao.Errors.Add(new("novoTotal", "O total ficou fora do limite."));
        var propoe = corpo.NovoTotal is not null || corpo.NovaEntrega is not null;
        if (negar && propoe) validacao.Errors.Add(new("decisao", "Negativa não leva preço nem prazo."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarSolicitacaoAsync(banco, id, ct) is not { } travada) return SolicitacaoNaoEncontrada();
        var (solicitacao, pedido) = travada;
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();
        if (solicitacao.Status != StatusSolicitacao.Pendente) return Recusado("A solicitação já foi respondida.");
        if (!Fechado(pedido)) return Recusado("O pedido não aceita mais resposta.");

        var agora = relogio.GetUtcNow();
        var cancelamento = solicitacao.Tipo == TipoSolicitacao.Cancelamento;
        if (cancelamento && propoe) return Campo("decisao", "Cancelamento não leva preço nem prazo.");

        if (negar) solicitacao.Negar(texto!, usuario.Id, agora);
        else if (cancelamento)
        {
            solicitacao.Aceitar(texto, usuario.Id, agora);
            if (await CancelarPedidoAsync(banco, pedido, solicitacao.Descricao!, usuario, agora, ct) is { } recusa) return Recusado(recusa);
        }
        else if (!propoe) solicitacao.Aceitar(texto, usuario.Id, agora);
        else
        {
            var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
            if (corpo.NovaEntrega < papelaria.Hoje(agora)) return Campo("novaEntrega", "A entrega não pode ficar no passado.");
            var vigente = await VigenteAsync(banco, pedido, ct);
            var total = corpo.NovoTotal is { } novo ? Precos.Centavos(novo) : vigente.Total;
            var sinal = await banco.ContasReceber.Where(c => c.PedidoId == pedido.Id && c.Tipo == TipoCobranca.Sinal && c.CanceladaEm == null).SumAsync(c => c.Valor, ct);
            // Devolver dinheiro é do módulo 4: o total não desce abaixo do sinal cobrado.
            if (total < sinal) return Campo("novoTotal", "O total não pode ficar abaixo do sinal cobrado.");
            var numero = await banco.PedidoVersoes.Where(v => v.PedidoId == pedido.Id).MaxAsync(v => v.Numero, ct);
            var itens = vigente.Itens.Select(i => i.Repetir(i.Sequencia)).ToList();
            var soma = vigente.Total - vigente.Ajuste;
            var proposta = PedidoVersao.Montar(pedido.Id, (short)(numero + 1), usuario.Id!.Value, total - soma, itens, agora)!;
            banco.Add(proposta);
            solicitacao.Propor(proposta.Id, corpo.NovaEntrega, texto, usuario.Id, agora);
        }

        pedido.SolicitacaoMudou(usuario.Id, agora);
        if (!cancelamento || negar) await AvisarClienteAsync(banco, pedido, "solicitacao_respondida", agora, ct);
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Ok(await UmaAsync(banco, solicitacao, usuario, ct));
    }

    private static async Task<IResult> Confirmar(Guid id, ConfirmacaoEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        ValidarVersao(validacao, versao);
        if (corpo.Confirma is null) validacao.Errors.Add(new("confirma", "Diga se confirma ou recusa."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarSolicitacaoAsync(banco, id, ct) is not { } travada) return SolicitacaoNaoEncontrada();
        var (solicitacao, pedido) = travada;
        var confirma = corpo.Confirma!.Value;
        // Repetir a mesma resposta não grava de novo.
        if (solicitacao.VersaoPropostaId is not null && solicitacao.Status == (confirma ? StatusSolicitacao.Aceita : StatusSolicitacao.RecusadaCliente))
            return Results.Ok(await UmaAsync(banco, solicitacao, usuario, ct));
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();
        if (solicitacao.Status != StatusSolicitacao.AguardandoCliente || !Fechado(pedido)) return Recusado("Não há proposta esperando o cliente.");

        var agora = relogio.GetUtcNow();
        if (confirma) await AplicarPropostaAsync(banco, pedido, solicitacao, usuario.Id, agora, ct);
        solicitacao.Confirmar(confirma);
        pedido.SolicitacaoMudou(usuario.Id, agora);
        await AvisarPapelariaAsync(banco, pedido, confirma ? "solicitacao_confirmada" : "solicitacao_recusada", agora, ct);
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Ok(await UmaAsync(banco, solicitacao, usuario, ct));
    }

    /// <summary>A proposta passa a valer: versão vigente, consumo, saldo e entrega. O sinal já cobrado não muda.</summary>
    private static async Task AplicarPropostaAsync(MaunzDbContext banco, Pedido pedido, Solicitacao solicitacao, Guid? usuarioId,
        DateTimeOffset agora, CancellationToken ct)
    {
        var vigente = await VigenteAsync(banco, pedido, ct);
        var proposta = await banco.PedidoVersoes.Include(v => v.Itens).SingleAsync(v => v.Id == solicitacao.VersaoPropostaId, ct);
        // Os itens são os mesmos: o consumo e o custo congelados no aceite são repetidos, antes de a versão ficar imutável.
        var antigos = vigente.Itens.ToDictionary(i => i.Id, i => i.Sequencia);
        var novos = proposta.Itens.ToDictionary(i => i.Sequencia, i => i.Id);
        var ids = antigos.Keys.ToList();
        var consumos = await banco.ItemConsumos.AsNoTracking().Where(c => ids.Contains(c.ItemId)).ToListAsync(ct);
        banco.AddRange(consumos.Select(c => new ItemConsumo(novos[antigos[c.ItemId]], c.InsumoId, c.Quantidade, c.CustoUnitario)));
        await banco.SaveChangesAsync(ct);

        proposta.RegistrarAceiteDoCliente(vigente.PercentualSinal!.Value, agora);
        proposta.AceitarPeloPapeleiro(vigente.PrazoProducaoDias!.Value, agora);
        pedido.ApontarVersao(proposta.Id, agora);
        if (solicitacao.NovaEntrega is { } entrega) pedido.PreverEntrega(entrega);

        var cobrancas = await banco.ContasReceber.Where(c => c.PedidoId == pedido.Id && c.CanceladaEm == null).ToListAsync(ct);
        var resto = proposta.Total - cobrancas.Where(c => c.Tipo == TipoCobranca.Sinal).Sum(c => c.Valor);
        var saldo = cobrancas.SingleOrDefault(c => c.Tipo == TipoCobranca.Saldo);
        var vencimento = solicitacao.NovaEntrega ?? saldo?.Vencimento ?? pedido.EntregaPrevista;
        if (saldo is null)
        {
            if (resto > 0) banco.Add(new ContaReceber(pedido.Id, TipoCobranca.Saldo, resto, vencimento, usuarioId, agora));
        }
        else if (resto > 0) saldo.Cobrar(resto, vencimento, usuarioId, agora);
        else saldo.Cancelar(usuarioId, agora);
    }

    private static async Task<IResult> Retirar(Guid id, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct, int? versao = null)
    {
        var validacao = new ValidationResult();
        versao = CadastroComum.LerVersao(seNaoMudou) ?? versao;
        ValidarVersao(validacao, versao);
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarSolicitacaoAsync(banco, id, ct) is not { } travada) return SolicitacaoNaoEncontrada();
        var (solicitacao, pedido) = travada;
        if (solicitacao.Status == StatusSolicitacao.Retirada) return Results.NoContent();
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();
        if (solicitacao.Status != StatusSolicitacao.Pendente) return Recusado("A solicitação já foi respondida.");

        solicitacao.Retirar();
        pedido.SolicitacaoMudou(usuario.Id, relogio.GetUtcNow());
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.NoContent();
    }

    private static async Task<IResult> Comentar(Guid id, ComentarioEntrada corpo, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var texto = ValidarTexto(validacao, "texto", corpo.Texto, "Escreva o comentário.");
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        if (!await banco.Pedidos.AnyAsync(p => p.Id == id, ct)) return PedidoRotas.NaoEncontrado();

        var comentario = new Comentario(id, usuario.Id!.Value, texto!, relogio.GetUtcNow());
        banco.Add(comentario);
        await banco.SaveChangesAsync(ct);
        var autor = await banco.Usuarios.Where(u => u.Id == comentario.AutorId).Select(u => u.Nome).SingleAsync(ct);
        return Results.Created($"/api/v1/pedidos/{id}/comentarios", new ComentarioResposta(comentario.Id, autor, comentario.Texto, comentario.CriadoEm));
    }

    private static async Task<IResult> Comentarios(Guid id, MaunzDbContext banco, CancellationToken ct)
    {
        if (!await banco.Pedidos.AnyAsync(p => p.Id == id, ct)) return PedidoRotas.NaoEncontrado();
        var comentarios = await (from c in banco.Comentarios.AsNoTracking()
                                 join u in banco.Usuarios.IgnoreQueryFilters() on c.AutorId equals u.Id
                                 where c.PedidoId == id
                                 orderby c.CriadoEm, c.Id
                                 select new ComentarioResposta(c.Id, u.Nome, c.Texto, c.CriadoEm)).ToListAsync(ct);
        return Results.Ok(comentarios);
    }
}
