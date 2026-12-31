using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Privacidade.Aplicacao;
using Maunz.Api.Modulos.Privacidade.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Privacidade.Entrega;

public sealed record PedidoDeDadosEntrada(string? Tipo);

public sealed record PedidoDeDadosResposta(Guid Id, string Tipo, string Status, DateTimeOffset PedidoEm, DateTimeOffset? AtendidoEm)
{
    public static PedidoDeDadosResposta De(PedidoTitular p) => new(p.Id, p.Tipo, p.Status, p.PedidoEm, p.AtendidoEm);
}

/// <summary>Cópia dos dados do titular (UC19): o cliente pede a própria; a papelaria gera a de quem não tem conta (RN75).</summary>
public sealed class DadosRotas : IRotas
{
    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var eu = rotas.MapGroup("/api/v1/eu/dados")
            .WithTags("Privacidade")
            .RequireAuthorization("cliente")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        eu.MapPost("/", Pedir)
            .WithName("PedirMeusDados")
            .WithSummary("Pede a cópia dos próprios dados (tipo \"copia\"); já nasce atendida.")
            .Produces<PedidoDeDadosResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        eu.MapGet("/{id:guid}", Obter)
            .WithName("ObterPedidoDeDados")
            .WithSummary("Um pedido de dados do próprio cliente.")
            .Produces<PedidoDeDadosResposta>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        eu.MapGet("/{id:guid}/copia", Baixar)
            .WithName("BaixarMeusDados")
            .WithSummary("ZIP com dados.json e as fotos ainda guardadas, gerado na hora.")
            .Produces<Stream>(StatusCodes.Status200OK, "application/zip")
            .ProducesProblem(StatusCodes.Status404NotFound);

        rotas.MapPost("/api/v1/clientes/{id:guid}/copia", DoCliente)
            .WithTags("Privacidade")
            .RequireAuthorization("papeleiro") // o admin também tem esse papel no Keycloak
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithName("GerarCopiaDoCliente")
            .WithSummary("A papelaria gera o ZIP com os dados de um cliente (RN75).")
            .Produces<Stream>(StatusCodes.Status200OK, "application/zip")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> Pedir(PedidoDeDadosEntrada corpo, MaunzDbContext banco, UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        if (usuario.ClienteId is not { } cliente)
            return Results.Problem(title: "Confirme seu e-mail para pedir seus dados.", statusCode: StatusCodes.Status403Forbidden);
        if (corpo.Tipo != PedidoTitular.Copia) return PedidoFluxoRotas.Campo("tipo", "O tipo é copia.");
        var pedido = await RegistrarAsync(banco, cliente, usuario.Id, relogio, ct);
        return Results.Created($"/api/v1/eu/dados/{pedido.Id}", PedidoDeDadosResposta.De(pedido));
    }

    private static async Task<IResult> Obter(Guid id, MaunzDbContext banco, UsuarioAtual usuario, CancellationToken ct) =>
        await MeuAsync(banco, id, usuario, ct) is { } pedido ? Results.Ok(PedidoDeDadosResposta.De(pedido)) : NaoEncontrado();

    private static async Task<IResult> Baixar(Guid id, MaunzDbContext banco, CopiaDosDados copia, UsuarioAtual usuario, HttpContext http, CancellationToken ct)
    {
        if (await MeuAsync(banco, id, usuario, ct) is not { Tipo: PedidoTitular.Copia } pedido) return NaoEncontrado();
        return await ZipAsync(copia, pedido.ClienteId, http, ct);
    }

    private static async Task<IResult> DoCliente(Guid id, MaunzDbContext banco, CopiaDosDados copia, UsuarioAtual usuario, TimeProvider relogio,
        HttpContext http, CancellationToken ct)
    {
        if (!await banco.Clientes.IgnoreQueryFilters().AnyAsync(c => c.Id == id, ct))
            return Results.Problem(title: "Cliente não encontrado.", statusCode: StatusCodes.Status404NotFound);
        await RegistrarAsync(banco, id, usuario.Id, relogio, ct);
        return await ZipAsync(copia, id, http, ct);
    }

    private static async Task<PedidoTitular> RegistrarAsync(MaunzDbContext banco, Guid cliente, Guid? usuario, TimeProvider relogio, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var pedido = PedidoTitular.DeCopia(cliente, usuario, agora);
        banco.Add(pedido);
        banco.Add(new Auditoria(usuario, "pedido_titular", pedido.Id, AcaoAuditoria.Criou, null, agora));
        await banco.SaveChangesAsync(ct);
        return pedido;
    }

    private static Task<PedidoTitular?> MeuAsync(MaunzDbContext banco, Guid id, UsuarioAtual usuario, CancellationToken ct) =>
        banco.PedidosTitular.AsNoTracking().SingleOrDefaultAsync(p => p.Id == id && p.ClienteId == usuario.ClienteId, ct);

    private static async Task<IResult> ZipAsync(CopiaDosDados copia, Guid cliente, HttpContext http, CancellationToken ct)
    {
        if (await copia.PrepararAsync(cliente, ct) is not { } escrever) return NaoEncontrado();
        http.Response.Headers.CacheControl = "no-store";
        return Results.Stream(saida => escrever(saida, http.RequestAborted), "application/zip", "meus-dados.zip");
    }

    private static IResult NaoEncontrado() => Results.Problem(title: "Pedido de dados não encontrado.", statusCode: StatusCodes.Status404NotFound);
}
