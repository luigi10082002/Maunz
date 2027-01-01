using Maunz.Api.Infra.Seguranca;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Privacidade.Aplicacao;
using Maunz.Api.Modulos.Privacidade.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Privacidade.Entrega;

public sealed record PedidoDeDadosEntrada(string? Tipo);

public sealed record PedidoDeDadosResposta(Guid Id, string Tipo, string Status, DateTimeOffset PedidoEm, DateTimeOffset? AtendidoEm, string? Motivo)
{
    public static PedidoDeDadosResposta De(PedidoTitular p) => new(p.Id, p.Tipo, p.Status, p.PedidoEm, p.AtendidoEm, p.Motivo);
}

public sealed record PedidoDeDadosNaFilaResposta(Guid Id, Guid ClienteId, string Cliente, int ClienteVersao, string Tipo, string Status,
    string? Motivo, DateTimeOffset PedidoEm, DateTimeOffset? AtendidoEm);

public sealed record RecusaEntrada(string? Motivo);

public sealed record AnonimizacaoEntrada(int? Versao, bool? Confirmacao);

public sealed record AnonimizacaoResposta(Guid ClienteId, DateTimeOffset AnonimizadoEm, string Conta);

/// <summary>
/// Cópia e exclusão dos dados do titular (UC19). A cópia sai na hora; a exclusão pedida pelo cliente espera o papeleiro
/// confirmar, anonimizando, ou recusar (RN65). Sem conta, a papelaria faz as duas (RN75).
/// </summary>
public sealed class DadosRotas : IRotas
{
    private const string BaixouACopia = """{"campos":["copia_baixada"]}""";

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var eu = rotas.MapGroup("/api/v1/eu/dados")
            .WithTags("Privacidade")
            .RequireAuthorization("cliente")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        eu.MapPost("/", Pedir)
            .RequireRateLimiting(LimitesDeTaxa.Dados)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName("PedirMeusDados")
            .WithSummary("Pede a cópia (tipo \"copia\", já atendida) ou a exclusão (\"exclusao\", pendente) dos próprios dados.")
            .Produces<PedidoDeDadosResposta>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        eu.MapGet("/", Meus)
            .WithName("ListarMeusPedidosDeDados")
            .WithSummary("Os últimos pedidos de dados do próprio cliente, o mais novo primeiro. 403 sem o e-mail confirmado.")
            .Produces<PedidoDeDadosResposta[]>();

        eu.MapGet("/{id:guid}", Obter)
            .WithName("ObterPedidoDeDados")
            .WithSummary("Um pedido de dados do próprio cliente.")
            .Produces<PedidoDeDadosResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        eu.MapGet("/{id:guid}/copia", Baixar)
            .RequireRateLimiting(LimitesDeTaxa.Copias)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName("BaixarMeusDados")
            .WithSummary("ZIP com dados.json e as fotos ainda guardadas, gerado na hora.")
            .Produces<Stream>(StatusCodes.Status200OK, "application/zip")
            .ProducesProblem(StatusCodes.Status404NotFound);

        rotas.MapPost("/api/v1/clientes/{id:guid}/copia", DoCliente)
            .WithTags("Privacidade")
            .RequireAuthorization("papeleiro") // o admin também tem esse papel no Keycloak
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .RequireRateLimiting(LimitesDeTaxa.Copias)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName("GerarCopiaDoCliente")
            .WithSummary("A papelaria gera o ZIP com os dados de um cliente (RN75).")
            .Produces<Stream>(StatusCodes.Status200OK, "application/zip")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        var equipe = rotas.MapGroup("/api/v1")
            .WithTags("Privacidade")
            .RequireAuthorization("papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        equipe.MapGet("/pedidos-de-dados", Fila)
            .WithName("ListarPedidosDeDados")
            .WithSummary("Pedidos dos titulares, o mais antigo primeiro (status opcional; tamanho até 100).")
            .Produces<ListaPaginada<PedidoDeDadosNaFilaResposta>>();

        equipe.MapPost("/pedidos-de-dados/{id:guid}/recusa", Recusar)
            .WithName("RecusarPedidoDeDados")
            .WithSummary("Recusa uma exclusão pendente, com motivo; repetir não muda nada.")
            .Produces<PedidoDeDadosResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        equipe.MapPost("/clientes/{id:guid}/anonimizacao", Anonimizar)
            .WithName("AnonimizarCliente")
            .WithSummary("Confirma a exclusão dos dados (RN65, RN74). Sem volta; repetir só insiste na conta do Keycloak.")
            .Produces<AnonimizacaoResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<IResult> Fila(MaunzDbContext banco, CancellationToken ct, string? status = null, int? pagina = null, int? tamanho = null)
    {
        var (numero, porPagina) = Respostas.Limites(pagina, tamanho);
        var consulta = from p in banco.PedidosTitular.AsNoTracking()
                       join c in banco.Clientes.IgnoreQueryFilters() on p.ClienteId equals c.Id
                       where status == null || p.Status == status
                       select new { p, c.Nome, c.Versao };
        var total = await consulta.CountAsync(ct);
        var linhas = await consulta.OrderBy(x => x.p.PedidoEm).ThenBy(x => x.p.Id).Skip((numero - 1) * porPagina).Take(porPagina).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<PedidoDeDadosNaFilaResposta>(
            [.. linhas.Select(x => new PedidoDeDadosNaFilaResposta(x.p.Id, x.p.ClienteId, x.Nome, x.Versao, x.p.Tipo, x.p.Status, x.p.Motivo,
                x.p.PedidoEm, x.p.AtendidoEm))],
            total, numero, porPagina));
    }

    private static async Task<IResult> Recusar(Guid id, RecusaEntrada corpo, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio,
        CancellationToken ct)
    {
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        var pedido = (await banco.PedidosTitular.FromSql($"SELECT * FROM pedido_titular WHERE id = {id} FOR UPDATE").ToListAsync(ct))
            .SingleOrDefault();
        if (pedido is null) return NaoEncontrado();
        if (pedido.Status == PedidoTitular.Recusado) return Results.Ok(PedidoDeDadosResposta.De(pedido));
        if (pedido.Status != PedidoTitular.Pendente) return PedidoFluxoRotas.Recusado("Este pedido já foi atendido.");
        if (Normalizacao.TextoOuNulo(corpo.Motivo) is not { } motivo) return PedidoFluxoRotas.Campo("motivo", "Informe o motivo.");

        var agora = relogio.GetUtcNow();
        pedido.Recusar(motivo, usuario.Id, agora);
        banco.Add(new Auditoria(usuario.Id, "pedido_titular", pedido.Id, AcaoAuditoria.Alterou, null, agora));
        await banco.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return Results.Ok(PedidoDeDadosResposta.De(pedido));
    }

    private static async Task<IResult> Anonimizar(Guid id, AnonimizacaoEntrada corpo, Anonimizacao anonimizacao, CancellationToken ct)
    {
        if (corpo.Versao is not { } versao) return PedidoFluxoRotas.Campo("versao", "Informe a versão atual do cadastro.");
        if (corpo.Confirmacao != true) return PedidoFluxoRotas.Campo("confirmacao", "Confirme: a exclusão dos dados não tem volta.");

        var r = await anonimizacao.ExecutarAsync(id, versao, ct);
        return r.Situacao switch
        {
            SituacaoDaAnonimizacao.Feita => Results.Ok(new AnonimizacaoResposta(id, r.AnonimizadoEm!.Value, r.Conta)),
            SituacaoDaAnonimizacao.NaoEncontrado => Results.Problem(title: "Cliente não encontrado.", statusCode: StatusCodes.Status404NotFound),
            SituacaoDaAnonimizacao.VersaoAntiga => Respostas.VersaoAntiga(),
            SituacaoDaAnonimizacao.PedidoAberto => PedidoFluxoRotas.Recusado("O cliente tem pedido aberto: entregue ou cancele antes."),
            _ => Results.Problem(title: "Não foi possível apagar as fotos. Nada mudou; tente de novo.",
                statusCode: StatusCodes.Status503ServiceUnavailable),
        };
    }

    private static async Task<IResult> Pedir(PedidoDeDadosEntrada corpo, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        if (usuario.ClienteId is not { } cliente) return SemEmailConfirmado();
        if (corpo.Tipo is not (PedidoTitular.Copia or PedidoTitular.Exclusao)) return PedidoFluxoRotas.Campo("tipo", "O tipo é copia ou exclusao.");
        var agora = relogio.GetUtcNow();
        var pedido = corpo.Tipo == PedidoTitular.Copia
            ? PedidoTitular.DeCopia(cliente, usuario.Id, agora)
            : PedidoTitular.DeExclusao(cliente, agora);
        try
        {
            await RegistrarAsync(banco, pedido, usuario.Id, ct);
        }
        catch (DbUpdateException erro) when (Respostas.ViolouIndice(erro, "pedido_titular_pendente_unico"))
        {
            return PedidoFluxoRotas.Recusado("Já há um pedido de exclusão esperando a papelaria.");
        }
        return Results.Created($"/api/v1/eu/dados/{pedido.Id}", PedidoDeDadosResposta.De(pedido));
    }

    private static async Task<IResult> Meus(MaunzDbContext banco, UsuarioAtual usuario, CancellationToken ct)
    {
        if (usuario.ClienteId is not { } cliente) return SemEmailConfirmado();
        var pedidos = await banco.PedidosTitular.AsNoTracking().Where(p => p.ClienteId == cliente)
            .OrderByDescending(p => p.PedidoEm).ThenByDescending(p => p.Id).Take(20).ToListAsync(ct);
        return Results.Ok(pedidos.Select(PedidoDeDadosResposta.De).ToArray());
    }

    private static IResult SemEmailConfirmado() =>
        Results.Problem(title: "Confirme seu e-mail para pedir seus dados.", statusCode: StatusCodes.Status403Forbidden);

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, UsuarioAtual usuario, CancellationToken ct) =>
        await MeuAsync(banco, id, usuario, ct) is { } pedido ? Results.Ok(PedidoDeDadosResposta.De(pedido)) : NaoEncontrado();

    private static async Task<IResult> Baixar(Guid id, MaunzDbContext banco, CopiaDosDados copia, UsuarioAtual usuario, TimeProvider relogio,
        HttpContext http, CancellationToken ct)
    {
        if (await MeuAsync(banco, id, usuario, ct) is not { Tipo: PedidoTitular.Copia } pedido) return NaoEncontrado();
        // Cada download fica no rastro, sem dado nenhum do titular.
        return await ZipAsync(copia, pedido.ClienteId, http, ct, async () =>
        {
            banco.Add(new Auditoria(usuario.Id, "pedido_titular", pedido.Id, AcaoAuditoria.Alterou, BaixouACopia, relogio.GetUtcNow()));
            await banco.SaveChangesAsync(ct);
        });
    }

    private static async Task<IResult> DoCliente(Guid id, MaunzDbContext banco, CopiaDosDados copia, UsuarioAtual usuario, TimeProvider relogio,
        HttpContext http, CancellationToken ct)
    {
        if (!await banco.Clientes.IgnoreQueryFilters().AnyAsync(c => c.Id == id, ct))
            return Results.Problem(title: "Cliente não encontrado.", statusCode: StatusCodes.Status404NotFound);
        await RegistrarAsync(banco, PedidoTitular.DeCopia(id, usuario.Id, relogio.GetUtcNow()), usuario.Id, ct);
        return await ZipAsync(copia, id, http, ct);
    }

    private static async Task RegistrarAsync(MaunzDbContext banco, PedidoTitular pedido, Guid? usuario, CancellationToken ct)
    {
        banco.Add(pedido);
        banco.Add(new Auditoria(usuario, "pedido_titular", pedido.Id, AcaoAuditoria.Criou, null, pedido.PedidoEm));
        await banco.SaveChangesAsync(ct);
    }

    private static Task<PedidoTitular?> MeuAsync(MaunzDbContext banco, Guid id, UsuarioAtual usuario, CancellationToken ct) =>
        banco.PedidosTitular.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && p.ClienteId == usuario.ClienteId, ct);

    private static async Task<IResult> ZipAsync(CopiaDosDados copia, Guid cliente, HttpContext http, CancellationToken ct,
        Func<Task>? antesDeEnviar = null)
    {
        if (await copia.PrepararAsync(cliente, ct) is not { } escrever) return NaoEncontrado();
        if (antesDeEnviar is not null) await antesDeEnviar();
        http.Response.Headers.CacheControl = "no-store";
        return Results.Stream(saida => escrever(saida, http.RequestAborted), "application/zip", "meus-dados.zip");
    }

    private static IResult NaoEncontrado() => Results.Problem(title: "Pedido de dados não encontrado.", statusCode: StatusCodes.Status404NotFound);
}
