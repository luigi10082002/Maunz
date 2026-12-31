using System.Text.Json;
using FluentValidation;
using Maunz.Api.Modulos.Compras.Dominio;

namespace Maunz.Api.Modulos.Compras.Entrega;

/// <summary>Corpo do POST e do PUT (o PUT troca tudo e exige a <c>versao</c> atual).</summary>
public sealed record CompraEntrada(Guid? FornecedorId, DateOnly? Previsao, string? Observacao, List<CompraItemEntrada>? Itens, int? Versao = null);

/// <summary>A quantidade por embalagem vem do cadastro do fornecedor no insumo; sem vínculo, 1. <c>Pedidos</c> é opcional (RN81).</summary>
public sealed record CompraItemEntrada(Guid? InsumoId, decimal? Embalagens, decimal? PrecoTotal, List<CompraPedidoEntrada>? Pedidos = null);

/// <summary>Quanto do item atende o pedido, na unidade do insumo.</summary>
public sealed record CompraPedidoEntrada(Guid? PedidoId, decimal? Quantidade);

public sealed record CompraEnvioEntrada(int? Versao = null);

public sealed record CompraCancelamentoEntrada(string? Motivo, int? Versao = null);

/// <summary>O que chegou, por item da compra, na unidade do insumo. Item fora da lista não chegou.</summary>
public sealed record CompraRecebimentoEntrada(DateOnly? RecebidoEm, List<CompraRecebidoEntrada>? Itens, bool ConfirmarExcedente = false);

public sealed record CompraRecebidoEntrada(Guid? ItemId, decimal? Quantidade);

public sealed record CompraResumoResposta(Guid Id, int Numero, Guid FornecedorId, string Fornecedor, string Status, DateOnly? Previsao,
    DateTimeOffset? EnviadaEm, decimal Total, int Versao, DateTimeOffset CriadoEm);

public sealed record CompraResposta(Guid Id, int Numero, Guid FornecedorId, string Fornecedor, string Status, DateOnly? Previsao, string? Observacao,
    DateTimeOffset? EnviadaEm, decimal Total, int Versao, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm, IReadOnlyList<CompraItemResposta> Itens);

public sealed record CompraItemResposta(Guid Id, Guid InsumoId, string Insumo, string Unidade, decimal Embalagens, decimal QuantidadePorEmbalagem,
    decimal QuantidadeTotal, decimal Recebido, decimal PrecoTotal, IReadOnlyList<PedidoAtendidoResposta> Pedidos);

public static class SituacaoDaCompra
{
    public static string Texto(StatusCompra status) => JsonNamingPolicy.SnakeCaseLower.ConvertName(status.ToString());
}

/// <summary>Formato e limites das colunas; o que depende do banco é conferido na rota.</summary>
public sealed class CompraValidador : AbstractValidator<CompraEntrada>
{
    public CompraValidador()
    {
        RuleFor(x => x.FornecedorId).NotEmpty().WithMessage("Informe o fornecedor.");
        RuleFor(x => x.Observacao).MaximumLength(2000);
        RuleFor(x => x.Itens).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Informe ao menos um item.")
            .Must(i => i!.Count <= 100).WithMessage("No máximo 100 itens.");
        RuleForEach(x => x.Itens).Cascade(CascadeMode.Stop).NotNull().WithMessage("Item vazio.").ChildRules(i =>
        {
            i.RuleFor(x => x.InsumoId).NotEmpty().WithMessage("Informe o insumo.");
            i.RuleFor(x => x.Embalagens).NotNull().WithMessage("Informe as embalagens.")
                .GreaterThan(0m).WithMessage("Informe um número maior que zero.")
                .PrecisionScale(12, 3, true).WithMessage("Até 9 dígitos e 3 casas decimais.");
            i.RuleFor(x => x.PrecoTotal).NotNull().WithMessage("Informe o preço total.")
                .GreaterThanOrEqualTo(0m).WithMessage("O preço não pode ser negativo.")
                .PrecisionScale(12, 2, true).WithMessage("Até 10 dígitos e 2 casas decimais.");
            i.RuleFor(x => x.Pedidos).Must(p => p!.Count <= 200).When(x => x.Pedidos is not null).WithMessage("No máximo 200 pedidos por item.");
            i.RuleForEach(x => x.Pedidos).Cascade(CascadeMode.Stop).NotNull().WithMessage("Pedido vazio.").ChildRules(p =>
            {
                p.RuleFor(x => x.PedidoId).NotEmpty().WithMessage("Informe o pedido.");
                p.RuleFor(x => x.Quantidade).NotNull().WithMessage("Informe a quantidade.")
                    .GreaterThan(0m).WithMessage("Informe um número maior que zero.")
                    .PrecisionScale(12, 3, true).WithMessage("Até 9 dígitos e 3 casas decimais.");
            });
        });
    }
}

public sealed class CompraRecebimentoValidador : AbstractValidator<CompraRecebimentoEntrada>
{
    public CompraRecebimentoValidador()
    {
        RuleFor(x => x.RecebidoEm).NotNull().WithMessage("Informe a data do recebimento.");
        RuleFor(x => x.Itens).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Informe ao menos um item.")
            .Must(i => i!.Count <= 100).WithMessage("No máximo 100 itens.");
        RuleForEach(x => x.Itens).Cascade(CascadeMode.Stop).NotNull().WithMessage("Item vazio.").ChildRules(i =>
        {
            i.RuleFor(x => x.ItemId).NotEmpty().WithMessage("Informe o item.");
            i.RuleFor(x => x.Quantidade).NotNull().WithMessage("Informe a quantidade.")
                .GreaterThan(0m).WithMessage("Informe um número maior que zero.")
                .PrecisionScale(12, 3, true).WithMessage("Até 9 dígitos e 3 casas decimais.");
        });
    }
}
