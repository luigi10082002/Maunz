using Maunz.Api.Infra.Seguranca;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Arquivos.Aplicacao;
using Maunz.Api.Modulos.Arquivos.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Arquivos.Entrega;

public sealed record ArquivoResposta(Guid Id, string Tipo, string Mime, int LarguraPx, int AlturaPx, long TamanhoBytes, string Url, DateTimeOffset ExpiraEm);

/// <summary>
/// Envio de foto e link temporário. O cliente alcança o que enviou e o que está nos próprios pedidos; o papeleiro, tudo.
/// O resto é 404 (CA99).
/// </summary>
public sealed class ArquivoRotas : IRotas
{
    public const int TamanhoMaximo = 20 * 1024 * 1024;

    /// <summary>Decodificar uma foto grande ocupa centenas de MB: poucas por vez.</summary>
    private static readonly SemaphoreSlim Processando = new(2);

    public void Mapear(IEndpointRouteBuilder rotas)
    {
        var grupo = rotas.MapGroup("/api/v1/arquivos")
            .WithTags("Arquivos")
            .RequireAuthorization("cliente_ou_papeleiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        grupo.MapPost("/", Enviar)
            .RequireRateLimiting(LimitesDeTaxa.Arquivos)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .WithName("EnviarArquivo")
            .WithSummary("Envia uma foto JPEG ou PNG de até 20 MB (multipart: arquivo e, opcional, tipo \"foto\" ou \"referencia\").")
            .DisableAntiforgery() // a autenticação é por token, sem cookie
            .WithMetadata(new RequestSizeLimitAttribute(TamanhoMaximo + 64 * 1024)) // a folga é do próprio multipart
            .Produces<ArquivoResposta>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

        grupo.MapGet("/{id:guid}/link", Link)
            .WithName("LinkDoArquivo")
            .WithSummary("Link temporário para a versão de tela (sRGB).")
            .Produces<LinkTemporario>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        grupo.MapGet("/{id:guid}/impressao", Impressao)
            .RequireAuthorization("papeleiro")
            .WithName("LinkDeImpressaoDoArquivo")
            .WithSummary("Link temporário para a versão de impressão (perfil de cor original).")
            .Produces<LinkTemporario>()
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> Enviar(IFormFile? arquivo, [FromForm] string? tipo, MaunzDbContext banco, Armazenamento armazenamento,
        UsuarioAtual usuario, TimeProvider relogio, CancellationToken ct)
    {
        if (!usuario.Papeleiro && usuario.ClienteId is null)
            return Results.Problem(title: "Confirme seu e-mail para enviar fotos.", statusCode: StatusCodes.Status403Forbidden);
        if (tipo is not (null or "foto" or "referencia")) return PedidoFluxoRotas.Campo("tipo", "O tipo é foto ou referencia.");
        if (arquivo is null || arquivo.Length == 0) return PedidoFluxoRotas.Campo("arquivo", "Escolha a foto.");
        if (arquivo.Length > TamanhoMaximo) return PedidoFluxoRotas.Campo("arquivo", "A foto passa de 20 MB.");

        ImagemPronta? imagem;
        string? erro;
        await Processando.WaitAsync(ct);
        try
        {
            using var original = new MemoryStream((int)arquivo.Length);
            await arquivo.CopyToAsync(original, ct);
            (imagem, erro) = CopiaDeTrabalho.Gerar(original.ToArray());
        }
        finally { Processando.Release(); }
        if (imagem is null) return PedidoFluxoRotas.Campo("arquivo", erro!);

        // O original não é guardado, e o nome que veio do aparelho não é usado nem registrado.
        var chave = $"fotos/{Guid.NewGuid():N}.{imagem.Extensao}";
        await armazenamento.GuardarAsync(chave, imagem.Tela, imagem.Mime, ct);
        await armazenamento.GuardarAsync(Arquivo.ChaveDeImpressao(chave), imagem.Impressao, imagem.Mime, ct);
        var registro = new Arquivo(usuario.Id!.Value, tipo == "referencia" ? TipoArquivo.Referencia : TipoArquivo.Foto, chave,
            imagem.Mime, imagem.Tela.Length, imagem.Largura, imagem.Altura, relogio.GetUtcNow());
        banco.Add(registro);
        await banco.SaveChangesAsync(ct);

        var link = await armazenamento.LinkAsync(chave);
        return Results.Created($"/api/v1/arquivos/{registro.Id}/link", new ArquivoResposta(registro.Id, PedidoRotas.Texto(registro.Tipo), imagem.Mime,
            imagem.Largura, imagem.Altura, registro.TamanhoBytes, link.Url, link.ExpiraEm));
    }

    private static async Task<IResult> Link(Guid id, MaunzDbContext banco, Armazenamento armazenamento, UsuarioAtual usuario, CancellationToken ct)
    {
        var consulta = banco.Arquivos.AsNoTracking().Where(a => a.Id == id && a.ExcluidoEm == null);
        if (!usuario.Papeleiro)
        {
            var pedidos = banco.Pedidos.Where(p => p.ClienteId == usuario.ClienteId).Select(p => p.Id);
            var itens = from v in banco.PedidoVersoes
                        join i in banco.Itens on v.Id equals i.VersaoId
                        where pedidos.Contains(v.PedidoId)
                        select i.Id;
            var solicitacoes = banco.Solicitacoes.Where(s => pedidos.Contains(s.PedidoId)).Select(s => s.Id);
            consulta = consulta.Where(a => a.UsuarioId == usuario.Id
                || banco.ItemArquivos.Any(x => x.ArquivoId == a.Id && itens.Contains(x.ItemId))
                || banco.SolicitacaoArquivos.Any(x => x.ArquivoId == a.Id && solicitacoes.Contains(x.SolicitacaoId)));
        }
        var chave = await consulta.Select(a => a.Chave).SingleOrDefaultAsync(ct);
        return chave is null ? NaoEncontrado() : Results.Ok(await armazenamento.LinkAsync(chave));
    }

    private static async Task<IResult> Impressao(Guid id, MaunzDbContext banco, Armazenamento armazenamento, CancellationToken ct)
    {
        var chave = await banco.Arquivos.AsNoTracking().Where(a => a.Id == id && a.ExcluidoEm == null).Select(a => a.Chave).SingleOrDefaultAsync(ct);
        return chave is null ? NaoEncontrado() : Results.Ok(await armazenamento.LinkAsync(Arquivo.ChaveDeImpressao(chave)));
    }

    private static IResult NaoEncontrado() => Results.Problem(title: "Arquivo não encontrado.", statusCode: StatusCodes.Status404NotFound);
}
