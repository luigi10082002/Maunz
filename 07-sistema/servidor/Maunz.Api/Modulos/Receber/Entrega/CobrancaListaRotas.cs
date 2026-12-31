using System.Globalization;
using Maunz.Api.Infra;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Infra.Rastro;
using Maunz.Api.Modulos.Pedidos.Entrega;
using Maunz.Api.Modulos.Receber.Dominio;
using Maunz.Api.Modulos.Usuarios.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Receber.Entrega;

/// <summary>Uma cobrança na lista da papelaria. <c>falta</c> é o que o pedido ainda precisa pagar para quitá-la (RN69).</summary>
public sealed record CobrancaNaListaResposta(Guid Id, Guid PedidoId, int PedidoNumero, Guid ClienteId, string Cliente, string Tipo,
    decimal Valor, decimal Falta, DateOnly? Vencimento, string Situacao);

/// <summary>As cobranças de todos os pedidos, com a situação calculada na hora: aberta, vencida, paga ou cancelada.</summary>
public sealed class CobrancaListaRotas : IRotas
{
    private const string Aberta = "aberta", Vencida = "vencida", Paga = "paga", Cancelada = "cancelada";

    public void Mapear(IEndpointRouteBuilder rotas) =>
        rotas.MapGet("/api/v1/cobrancas", Listar)
            .RequireAuthorization("papeleiro_ou_financeiro")
            .AddEndpointFilter<UsuarioAtualFiltro>()
            .WithTags("Contas a receber")
            .WithName("ListarCobrancas")
            .WithSummary("Cobranças por vencimento (situacao=aberta|vencida|paga|cancelada, vencimentoAte=AAAA-MM-DD, clienteId; tamanho até 100).")
            .Produces<ListaPaginada<CobrancaNaListaResposta>>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesValidationProblem(StatusCodes.Status422UnprocessableEntity);

    internal sealed class Linha
    {
        public required ContaReceber Conta { get; init; }
        public int Numero { get; init; }
        public Guid ClienteId { get; init; }
        public required string Cliente { get; init; }
        /// <summary>Quanto o líquido do pedido precisa alcançar para a cobrança estar paga.</summary>
        public decimal Alvo { get; init; }
        public decimal Liquido { get; init; }
    }

    private static async Task<IResult> Listar(MaunzDbContext banco, TimeProvider relogio, CancellationToken ct, string? situacao = null,
        string? vencimentoAte = null, string? clienteId = null, int? pagina = null, int? tamanho = null)
    {
        var erros = new FluentValidation.Results.ValidationResult();
        situacao = Normalizacao.TextoOuNulo(situacao);
        if (situacao is not (null or Aberta or Vencida or Paga or Cancelada))
            erros.Errors.Add(new("situacao", "Use aberta, vencida, paga ou cancelada."));
        DateOnly? ate = null;
        if (Normalizacao.TextoOuNulo(vencimentoAte) is { } texto)
        {
            if (DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data)) ate = data;
            else erros.Errors.Add(new("vencimentoAte", "Informe a data como AAAA-MM-DD."));
        }
        Guid? cliente = null;
        if (Normalizacao.TextoOuNulo(clienteId) is { } id)
        {
            if (Guid.TryParse(id, out var lido)) cliente = lido;
            else erros.Errors.Add(new("clienteId", "Cliente inválido."));
        }
        if (!erros.IsValid) return Respostas.Invalido(erros);

        var (numero, itensPorPagina) = Respostas.Limites(pagina, tamanho);
        var hoje = (await banco.Papelarias.AsNoTracking().SingleAsync(ct)).Hoje(relogio.GetUtcNow());

        var consulta = Consulta(banco);
        if (cliente is not null) consulta = consulta.Where(l => l.ClienteId == cliente);
        if (ate is not null) consulta = consulta.Where(l => l.Conta.Vencimento <= ate);
        consulta = situacao switch
        {
            Aberta => EmAberto(consulta).Where(l => l.Conta.Vencimento == null || l.Conta.Vencimento >= hoje),
            Vencida => EmAberto(consulta).Where(l => l.Conta.Vencimento < hoje),
            Paga => consulta.Where(l => l.Conta.CanceladaEm == null && l.Liquido >= l.Alvo),
            Cancelada => consulta.Where(l => l.Conta.CanceladaEm != null),
            _ => consulta,
        };

        var total = await consulta.CountAsync(ct);
        var linhas = await consulta.OrderBy(l => l.Conta.Vencimento).ThenBy(l => l.Numero).ThenBy(l => l.Conta.Tipo).ThenBy(l => l.Conta.Id)
            .Skip((numero - 1) * itensPorPagina).Take(itensPorPagina).ToListAsync(ct);
        return Results.Ok(new ListaPaginada<CobrancaNaListaResposta>([.. linhas.Select(l => Resposta(l, hoje))], total, numero, itensPorPagina));
    }

    /// <summary>Todas as cobranças, com o que é preciso para saber se estão pagas (também usada no fluxo de caixa).</summary>
    internal static IQueryable<Linha> Consulta(MaunzDbContext banco)
    {
        // Cliente excluído do cadastro continua devendo: a lista o mostra.
        return from conta in banco.ContasReceber.AsNoTracking()
                       join pedido in banco.Pedidos on conta.PedidoId equals pedido.Id
                       join versao in banco.PedidoVersoes on pedido.VersaoVigenteId equals (Guid?)versao.Id
                       join dono in banco.Clientes.IgnoreQueryFilters() on pedido.ClienteId equals dono.Id
                       select new Linha
                       {
                           Conta = conta,
                           Numero = pedido.Numero,
                           ClienteId = dono.Id,
                           Cliente = dono.Nome,
                           Alvo = conta.Tipo == TipoCobranca.Sinal && conta.Valor < versao.Total ? conta.Valor : versao.Total,
                           Liquido = banco.Recebimentos
                                   .Where(r => r.EstornadoEm == null && banco.ContasReceber.Any(c => c.Id == r.ContaId && c.PedidoId == pedido.Id))
                                   .Sum(r => r.Valor)
                               - banco.Devolucoes.Where(d => d.PedidoId == pedido.Id).Sum(d => d.Valor),
                       };
    }

    /// <summary>Não cancelada e ainda não coberta: as abertas e as vencidas (também usada no caixa e no painel).</summary>
    internal static IQueryable<Linha> EmAberto(IQueryable<Linha> cobrancas) =>
        cobrancas.Where(l => l.Conta.CanceladaEm == null && l.Liquido < l.Alvo);

    internal static decimal Falta(Linha l) => Math.Min(l.Conta.Valor, l.Alvo - l.Liquido);

    private static CobrancaNaListaResposta Resposta(Linha l, DateOnly hoje)
    {
        var situacao = l.Conta.CanceladaEm is not null ? Cancelada
            : l.Liquido >= l.Alvo ? Paga
            : l.Conta.Vencimento < hoje ? Vencida
            : Aberta;
        var falta = situacao is Paga or Cancelada ? 0m : Falta(l);
        return new(l.Conta.Id, l.Conta.PedidoId, l.Numero, l.ClienteId, l.Cliente, PedidoRotas.Texto(l.Conta.Tipo),
            l.Conta.Valor, falta, l.Conta.Vencimento, situacao);
    }
}
