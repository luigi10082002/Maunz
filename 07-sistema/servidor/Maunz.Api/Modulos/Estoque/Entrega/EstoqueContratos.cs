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
