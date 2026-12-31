using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;

namespace Maunz.Api.Modulos.Estoque.Entrega;

/// <summary>Saldo de um insumo. <c>Baixo</c> é saldo menor que o mínimo (RN84); o excluído nunca é baixo.</summary>
public sealed record SaldoResposta(Guid InsumoId, string Nome, string Unidade, decimal Saldo, decimal EstoqueMinimo, bool Baixo, bool Excluido);

/// <summary>Uma linha do extrato; a quantidade tem sinal.</summary>
public sealed record MovimentoResposta(Guid Id, string Tipo, decimal Quantidade, decimal CustoUnitario, string? Observacao, DateTimeOffset CriadoEm,
    string? CriadoPor, Guid? CompraId, int? CompraNumero, Guid? EstornaId, Guid? InventarioId);

/// <summary>Saída, perda ou sobra. A quantidade vai sem sinal, na unidade do insumo.</summary>
public sealed record MovimentoEntrada(string? Tipo, decimal? Quantidade, string? Observacao = null);

public sealed record EstornoDeMovimentoEntrada(string? Motivo);

/// <summary>A contagem física. <c>SaldoVisto</c> é o saldo que a pessoa via ao contar.</summary>
public sealed record InventarioEntrada(DateTimeOffset? ContadoEm, IReadOnlyList<InventarioItemEntrada>? Itens, string? Observacao = null);

public sealed record InventarioItemEntrada(Guid? InsumoId, decimal? Contado, decimal? SaldoVisto);

public sealed record InventarioResposta(Guid Id, DateTimeOffset ContadoEm, string? Observacao, string? CriadoPor,
    IReadOnlyList<InventarioItemResposta> Itens);

/// <summary><c>Diferenca</c> é o contado menos o saldo do sistema; só a diferente de zero virou ajuste.</summary>
public sealed record InventarioItemResposta(Guid InsumoId, string Nome, string Unidade, decimal SaldoSistema, decimal Contado, decimal Diferenca);

/// <summary>Item do 409: o saldo mudou desde a leitura.</summary>
public sealed record SaldoMudadoResposta(Guid InsumoId, string Nome, decimal SaldoVisto, decimal SaldoAtual);

public sealed class InventarioValidador : AbstractValidator<InventarioEntrada>
{
    public const int MaximoDeItens = 1000;
    private const decimal Limite = 1_000_000_000m;

    public InventarioValidador(TimeProvider relogio)
    {
        RuleFor(x => x.ContadoEm).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Informe quando foi contado.")
            // Folga para o relógio do aparelho.
            .Must(c => c <= relogio.GetUtcNow().AddMinutes(5)).WithMessage("A contagem não pode ser no futuro.");
        RuleFor(x => x.Observacao).MaximumLength(PedidoSolicitacaoRotas.MaximoDoTexto)
            .WithMessage($"O texto passa de {PedidoSolicitacaoRotas.MaximoDoTexto} letras.");
        RuleFor(x => x.Itens).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Informe ao menos um item.")
            .Must(i => i!.Count <= MaximoDeItens).WithMessage($"A contagem vai até {MaximoDeItens} itens.");
        RuleForEach(x => x.Itens).Cascade(CascadeMode.Stop).NotNull().WithMessage("Item vazio.").ChildRules(i =>
        {
            i.RuleFor(x => x.InsumoId).NotEmpty().WithMessage("Informe o insumo.");
            i.RuleFor(x => x.Contado).Cascade(CascadeMode.Stop)
                .NotNull().WithMessage("Informe o contado.")
                .GreaterThanOrEqualTo(0m).WithMessage("O contado não pode ser negativo.")
                .LessThan(Limite).WithMessage("O contado ficou fora do limite.")
                .Must(q => decimal.Round(q!.Value, 3) == q).WithMessage("O contado vai até 3 casas.");
            // Pode ser negativo: a baixa de produção deixa (RN83).
            i.RuleFor(x => x.SaldoVisto).NotNull().WithMessage("Informe o saldo visto.");
        });
    }
}

public sealed class MovimentoValidador : AbstractValidator<MovimentoEntrada>
{
    private const decimal Limite = 1_000_000_000m;

    public static TipoMovimento? Tipo(string? texto) => Normalizacao.TextoOuNulo(texto) switch
    {
        "saida_manual" => TipoMovimento.SaidaManual,
        "perda" => TipoMovimento.Perda,
        "sobra" => TipoMovimento.Sobra,
        _ => null,
    };

    public MovimentoValidador()
    {
        RuleFor(x => x.Tipo).Must(t => Tipo(t) is not null).WithMessage("O tipo é saida_manual, perda ou sobra.");
        RuleFor(x => x.Quantidade).Cascade(CascadeMode.Stop)
            .NotNull().WithMessage("Informe a quantidade.")
            .GreaterThan(0m).WithMessage("A quantidade tem de ser maior que zero.")
            .LessThan(Limite).WithMessage("A quantidade ficou fora do limite.")
            .Must(q => decimal.Round(q!.Value, 3) == q).WithMessage("A quantidade vai até 3 casas.");
        // Devolução ao fornecedor é saída com motivo; só a sobra dispensa (RN85).
        RuleFor(x => x.Observacao)
            .Must(o => !string.IsNullOrWhiteSpace(o)).WithMessage("Informe o motivo.")
            .When(x => Tipo(x.Tipo) is TipoMovimento.SaidaManual or TipoMovimento.Perda);
        RuleFor(x => x.Observacao).MaximumLength(PedidoSolicitacaoRotas.MaximoDoTexto)
            .WithMessage($"O texto passa de {PedidoSolicitacaoRotas.MaximoDoTexto} letras.");
    }
}

public sealed class EstornoDeMovimentoValidador : AbstractValidator<EstornoDeMovimentoEntrada>
{
    public EstornoDeMovimentoValidador() =>
        RuleFor(x => x.Motivo).Cascade(CascadeMode.Stop)
            .Must(m => !string.IsNullOrWhiteSpace(m)).WithMessage("Informe o motivo do estorno.")
            .MaximumLength(PedidoSolicitacaoRotas.MaximoDoTexto).WithMessage($"O texto passa de {PedidoSolicitacaoRotas.MaximoDoTexto} letras.");
}
