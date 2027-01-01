using FluentValidation.Results;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Cadastros.Entrega;
using Maunz.Api.Modulos.Pedidos.Aplicacao;
using Maunz.Api.Modulos.Pedidos.Dominio;
using Maunz.Api.Modulos.Producao.Aplicacao;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Receber.Entrega;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Pedidos.Entrega;

/// <summary>
/// Resumo, envio, devolução, aceite e, depois do sinal, produção, pronto e entrega. As mudanças de situação travam a linha do pedido até o fim da transação,
/// e gravam histórico e avisos (outbox) junto com o dado.
/// </summary>
public sealed class PedidoFluxoRotas : IRotas
{
    public const int MaximoDoComentario = 1000;
    public const int MaximoDoPrazoDias = 3650;

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/pedidos/{id:guid}")
            .WithTags("Pedidos")
            .RequireAuthorization("cliente_ou_papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .AddEndpointFilter<DonoDoPedidoFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapGet("/resumo", Resumo)
            .WithName("ResumoDoPedido")
            .WithSummary("Itens, total, sinal, saldo e o texto que o cliente confirma.")
            .Produces<ResumoResposta>();

        grupo.MapPost("/envio", Enviar)
            .WithName("EnviarPedido")
            .WithSummary("Envia o rascunho com a conferência marcada e congela preço e escolhas.")
            .Produces<PedidoResposta>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapPost("/devolucao", Devolver)
            .RequireAuthorization("papeleiro")
            .WithName("DevolverPedido")
            .WithSummary("Devolve o pedido enviado para rascunho, com um comentário.")
            .Produces<PedidoResposta>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapPost("/aceite", Aceitar)
            .RequireAuthorization("papeleiro")
            .WithName("AceitarPedido")
            .WithSummary("Fecha o pedido: grava o consumo de insumos e cria as cobranças. Repetir não duplica nada.")
            .Produces<PedidoResposta>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict);

        grupo.MapPost("/situacao", MudarSituacao)
            .RequireAuthorization("papeleiro")
            .WithName("MudarSituacaoDoPedido")
            .WithSummary("Leva o pedido a em_producao, pronto ou entregue. Sem o pagamento, recusa dizendo o que falta. Entrar em produção baixa os insumos e devolve os alertas. Repetir não duplica nada.")
            .Produces<PedidoResposta>()
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    internal static IResult Recusado(string motivo) => Results.Problem(title: motivo, statusCode: StatusCodes.Status409Conflict);

    internal static IResult Campo(string campo, string mensagem) => Respostas.Invalido(new([new ValidationFailure(campo, mensagem)]));

    private static async Task<IResult> Resumo(Guid id, MaunzDbContext banco, CancellationToken ct)
    {
        if (await PedidoRotas.CarregarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        // Depois do aceite valem as cobranças gravadas, mesmo que o percentual mude.
        var cobrancas = await banco.ContasReceber.AsNoTracking().Where(c => c.PedidoId == id && c.CanceladaEm == null).ToListAsync(ct);
        var vigente = await (from p in banco.Pedidos
                             join v in banco.PedidoVersoes on p.VersaoVigenteId equals (Guid?)v.Id
                             where p.Id == id
                             select new { v.Ajuste, v.PercentualSinal }).SingleAsync(ct);
        // O rascunho segue a configuração; enviado, vale o % copiado na versão.
        var percentual = vigente.PercentualSinal ?? papelaria.PercentualSinal;
        var sinal = cobrancas.Count > 0
            ? cobrancas.Where(c => c.Tipo == TipoCobranca.Sinal).Sum(c => c.Valor)
            : Precos.Sinal(pedido.Total, percentual);
        return Results.Ok(new ResumoResposta(pedido.Id, pedido.Numero, pedido.Situacao, pedido.Itens, vigente.Ajuste, pedido.Total,
            percentual, sinal, pedido.Total - sinal, papelaria.TextoConfirmacao, pedido.Versao));
    }

    /// <summary>O pedido com a linha travada: quem chegar junto espera e lê o que ficou gravado.</summary>
    internal static async Task<Pedido?> TravarAsync(MaunzDbContext banco, Guid id, CancellationToken ct)
    {
        await banco.Database.ExecuteSqlAsync($"SELECT 1 FROM pedido WHERE id = {id} FOR UPDATE", ct);
        return await banco.Pedidos.SingleOrDefaultAsync(p => p.Id == id, ct);
    }

    internal static Task<PedidoVersao> VigenteAsync(MaunzDbContext banco, Pedido pedido, CancellationToken ct) =>
        banco.PedidoVersoes.Include(v => v.Itens).ThenInclude(i => i.Opcoes).SingleAsync(v => v.Id == pedido.VersaoVigenteId, ct);

    private static async Task<IResult> Enviar(Guid id, EnvioEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (corpo.Conferencia != true) validacao.Errors.Add(new("conferencia", "Falta confirmar a conferência."));
        if (corpo.Total is null) validacao.Errors.Add(new("total", "Informe o total conferido no resumo."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();
        if (pedido.Status != StatusPedido.Rascunho) return Recusado("Só rascunho pode ser enviado.");

        var vigente = await VigenteAsync(banco, pedido, ct);
        if (vigente.Itens.Count == 0) return Campo("itens", "O pedido não tem itens.");

        var catalogo = new CatalogoDosItens(banco);
        var itens = new List<ItemVersao>();
        var ordenados = vigente.Itens.OrderBy(i => i.Sequencia).ToList();
        for (var i = 0; i < ordenados.Count; i++)
        {
            var avaliacao = await catalogo.AvaliarAsync(ordenados[i], ct);
            if (avaliacao.Atual is { } atual) itens.Add(atual);
            else validacao.Errors.Add(new($"itens[{i}]", avaliacao.Motivo!));
        }
        if (!validacao.IsValid) return Respostas.Invalido(validacao);
        validacao.Errors.AddRange((await FotosDoPedido.BorradasAsync(banco, itens, ct)).Select(e => new ValidationFailure(e.Campo, e.Mensagem)));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        // Congela (RN57): a cópia e o preço gravados passam a ser os do catálogo de agora.
        banco.Itens.RemoveRange(ordenados);
        banco.Itens.AddRange(itens);
        if (!vigente.SubstituirItens(itens) || vigente.Total >= 10_000_000_000m) return Campo("itens", "O total do pedido ficou fora do limite.");
        if (vigente.Total != corpo.Total!.Value) return Recusado("O preço mudou. Confira o resumo de novo.");

        var agora = relogio.GetUtcNow();
        var (historico, recusa) = pedido.MudarSituacao(StatusPedido.Enviado, usuario.Lado(),
            new(DadosValidos: true, ConferenciaConfirmada: true), usuario.Id, agora);
        if (recusa is not null) return Recusado(recusa);
        vigente.RegistrarAceiteDoCliente(await banco.Papelarias.Select(p => p.PercentualSinal).SingleAsync(ct), agora);
        banco.Add(historico!);
        await AvisarPapelariaAsync(banco, pedido, "pedido_enviado", agora, ct);
        return await ConcluirAsync(banco, transacao, id, ct);
    }

    private static async Task<IResult> Devolver(Guid id, DevolucaoEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        var texto = Normalizacao.TextoOuNulo(corpo.Comentario);
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (texto is null) validacao.Errors.Add(new("comentario", "O comentário é obrigatório para devolver o pedido."));
        else if (texto.Length > MaximoDoComentario) validacao.Errors.Add(new("comentario", $"O comentário passa de {MaximoDoComentario} letras."));
        if (Math.Abs(corpo.Ajuste ?? 0m) >= 10_000_000_000m) validacao.Errors.Add(new("ajuste", "O ajuste ficou fora do limite."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();

        var agora = relogio.GetUtcNow();
        var condicoes = new CondicoesDaMudanca(Motivo: texto);
        if (Situacoes.Recusa(pedido.Status, StatusPedido.Rascunho, QuemMuda.Papeleiro, condicoes) is { } recusa) return Recusado(recusa);

        // A versão enviada fica como registro: o rascunho segue numa cópia.
        var enviada = await VigenteAsync(banco, pedido, ct);
        var rascunho = PedidoVersao.Montar(id, (short)(enviada.Numero + 1), usuario.Id!.Value, corpo.Ajuste ?? enviada.Ajuste,
            [.. enviada.Itens.Select(i => i.Repetir(i.Sequencia))], agora);
        if (rascunho is null) return Campo("ajuste", "O desconto passa do total do pedido.");
        if (rascunho.Total >= 10_000_000_000m) return Campo("ajuste", "O total do pedido ficou fora do limite.");
        banco.Add(rascunho);
        await banco.SaveChangesAsync(ct); // a versão nova vai primeiro (ver Pedido)
        var historico = pedido.MudarSituacao(StatusPedido.Rascunho, QuemMuda.Papeleiro, condicoes, usuario.Id, agora).Historico;
        pedido.ApontarVersao(rascunho.Id, agora);
        banco.AddRange(historico!, new Comentario(id, usuario.Id.Value, texto!, agora));
        await AvisarClienteAsync(banco, pedido, "pedido_devolvido", agora, ct);
        return await ConcluirAsync(banco, transacao, id, ct);
    }

    private static async Task<IResult> Aceitar(Guid id, AceiteEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (corpo.PrazoProducaoDias is null or < 1 or > MaximoDoPrazoDias)
            validacao.Errors.Add(new("prazoProducaoDias", $"O prazo de produção vai de 1 a {MaximoDoPrazoDias} dias."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        // Já aceito (CA93): devolve o pedido como está, sem gravar nada.
        if (pedido.FechadoEm is not null && pedido.Status != StatusPedido.Cancelado)
            return Results.Ok(await PedidoRotas.CarregarAsync(banco, id, ct));
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();

        var agora = relogio.GetUtcNow();
        var prazo = (short)corpo.PrazoProducaoDias!.Value;
        var condicoes = new CondicoesDaMudanca(VersaoAceitaEhAMaisRecente: true); // a versão do pedido conferiu acima
        if (Situacoes.Recusa(pedido.Status, StatusPedido.AguardandoSinal, QuemMuda.Papeleiro, condicoes) is { } recusa) return Recusado(recusa);

        var vigente = await VigenteAsync(banco, pedido, ct);
        // O consumo entra antes de a versão ser marcada como aceita: depois disso o banco não deixa incluir.
        await GravarConsumoAsync(banco, vigente.Itens, ct);
        await banco.SaveChangesAsync(ct);

        var historico = pedido.MudarSituacao(StatusPedido.AguardandoSinal, QuemMuda.Papeleiro, condicoes, usuario.Id, agora).Historico;
        vigente.AceitarPeloPapeleiro(prazo, agora);
        banco.Add(historico!);
        var sinal = Precos.Sinal(vigente.Total, vigente.PercentualSinal!.Value);
        // Sem sinal a pagar, nada mais tiraria o pedido de "Aguardando sinal" (RN70).
        if (sinal == 0) banco.Add(pedido.MudarSituacao(StatusPedido.SinalPago, QuemMuda.Papeleiro, new(SinalCoberto: true), usuario.Id, agora).Historico!);
        var papelaria = await banco.Papelarias.AsNoTracking().SingleAsync(ct);
        var entrega = Pedido.EntregaNoAceite(sinal, papelaria.Hoje(agora), prazo);
        if (entrega is { } data) pedido.PreverEntrega(data);
        // Valor zero não vira cobrança (sinal de 0% ou de 100%).
        if (sinal > 0) banco.Add(new ContaReceber(id, TipoCobranca.Sinal, sinal, null, usuario.Id, agora));
        if (vigente.Total - sinal > 0) banco.Add(new ContaReceber(id, TipoCobranca.Saldo, vigente.Total - sinal, entrega, usuario.Id, agora));
        await AvisarClienteAsync(banco, pedido, "pedido_aceito", agora, ct);
        return await ConcluirAsync(banco, transacao, id, ct);
    }

    private static async Task<IResult> MudarSituacao(Guid id, SituacaoEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        var validacao = new ValidationResult();
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? corpo.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        // As outras situações têm rota própria (envio, aceite, pagamento, cancelamento).
        StatusPedido[] destinos = [StatusPedido.EmProducao, StatusPedido.Pronto, StatusPedido.Entregue];
        var para = destinos.Where(s => PedidoRotas.Texto(s) == corpo.Situacao).Cast<StatusPedido?>().FirstOrDefault();
        if (para is null) validacao.Errors.Add(new("situacao", "A situação deve ser em_producao, pronto ou entregue."));
        if (!validacao.IsValid) return Respostas.Invalido(validacao);

        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        if (await TravarAsync(banco, id, ct) is not { } pedido) return PedidoRotas.NaoEncontrado();
        // Já está lá: o reenvio devolve o pedido como está, mesmo com a versão de antes.
        if (pedido.Status == para) return Results.Ok(await PedidoRotas.CarregarAsync(banco, id, ct));
        if (pedido.Versao != versao!.Value) return Respostas.VersaoAntiga();

        var saldo = (await RecebimentoRotas.DinheiroAsync(banco, pedido, ct)).Saldo;
        var condicoes = new CondicoesDaMudanca(SinalCoberto: saldo.SinalCoberto, SaldoPago: saldo.SaldoPago,
            SolicitacaoAberta: await PedidoSolicitacaoRotas.TemAbertaAsync(banco, id, ct));
        if (FaltaPagar(pedido.Status, para!.Value, saldo) is { } falta) return Campo("situacao", falta);
        var agora = relogio.GetUtcNow();
        var (historico, recusa) = pedido.MudarSituacao(para.Value, QuemMuda.Papeleiro, condicoes, usuario.Id, agora);
        if (recusa is not null) return Campo("situacao", recusa);

        banco.Add(historico!);
        var alertas = para == StatusPedido.EmProducao
            ? await BaixaDeInsumos.LancarAsync(banco, await VigenteAsync(banco, pedido, ct), usuario.Id, agora, ct)
            : [];
        await AvisarClienteAsync(banco, pedido, $"pedido_{PedidoRotas.Texto(para.Value)}", agora, ct);
        return await ConcluirAsync(banco, transacao, id, ct, alertas);
    }

    /// <summary>
    /// Produção só com o sinal coberto e entrega só com o saldo pago (RN41). Diz quanto falta, também antes de
    /// "Sinal pago", quando a tabela 7.2 só diria que a mudança não existe.
    /// </summary>
    private static string? FaltaPagar(StatusPedido de, StatusPedido para, Saldo saldo)
    {
        var (motivo, falta) = (de, para) switch
        {
            (StatusPedido.AguardandoSinal or StatusPedido.SinalPago, StatusPedido.EmProducao) =>
                ("O sinal ainda não foi pago por inteiro", saldo.Sinal - saldo.Liquido),
            (StatusPedido.Pronto, StatusPedido.Entregue) => ("Há saldo em aberto", saldo.APagar),
            _ => ("", 0m),
        };
        return falta > 0 ? $"{motivo}: faltam R$ {falta.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("pt-BR"))}." : null;
    }

    internal static async Task GravarConsumoAsync(MaunzDbContext banco, IReadOnlyCollection<ItemVersao> itens, CancellationToken ct)
    {
        var modelos = itens.Select(i => i.ModeloId).ToList();
        var fichas = (await (from f in banco.Fichas
                             join i in banco.FichaItens on f.Id equals i.FichaId
                             where f.Vigente && modelos.Contains(f.ModeloId)
                             select new { f.ModeloId, Linha = i }).AsNoTracking().ToListAsync(ct)).ToLookup(x => x.ModeloId, x => x.Linha);
        var consumos = itens.Select(i => (i.Id, Insumos: Consumo.Do(i, fichas[i.ModeloId]))).ToList();
        var usados = consumos.SelectMany(c => c.Insumos.Keys).ToList();
        // O insumo excluído depois de entrar na ficha continua tendo custo.
        var custos = await banco.Insumos.IgnoreQueryFilters().Where(i => usados.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.CustoUnitario, ct);
        banco.AddRange(consumos.SelectMany(c => c.Insumos.Select(x => new ItemConsumo(c.Id, x.Key, x.Value, custos[x.Key]))));
    }

    internal static async Task AvisarPapelariaAsync(MaunzDbContext banco, Pedido pedido, string tipo, DateTimeOffset agora, CancellationToken ct)
    {
        var papeleiros = await banco.UsuarioPapeis.Where(p => p.Papel == PapelAcesso.Papeleiro).Select(p => p.UsuarioId).ToListAsync(ct);
        banco.AddRange(papeleiros.Select(u => new Notificacao(u, pedido.Id, tipo, agora)));
    }

    /// <summary>Cliente sem conta (balcão e WhatsApp) não tem para quem avisar.</summary>
    internal static async Task AvisarClienteAsync(MaunzDbContext banco, Pedido pedido, string tipo, DateTimeOffset agora, CancellationToken ct)
    {
        var usuario = await banco.Clientes.IgnoreQueryFilters().Where(c => c.Id == pedido.ClienteId)
            .Select(c => c.AnonimizadoEm == null ? c.UsuarioId : null).SingleAsync(ct);
        if (usuario is { } id) banco.Add(new Notificacao(id, pedido.Id, tipo, agora));
    }

    private static async Task<IResult> ConcluirAsync(MaunzDbContext banco, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transacao, Guid id, CancellationToken ct,
        List<string>? alertas = null)
    {
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        var resposta = await PedidoRotas.CarregarAsync(banco, id, ct);
        return Results.Ok(alertas is { Count: > 0 } ? resposta! with { Alertas = alertas } : resposta);
    }
}
