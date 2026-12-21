using FluentValidation;
using Maunz.Api.Infra.Entrega;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

public sealed record IncompatibilidadeEntrada(Guid? OpcaoAId, Guid? OpcaoBId, string? Mensagem);

public sealed record DependenciaEntrada(Guid? OpcaoId, Guid? RequerOpcaoId);

/// <summary>Corpo do PUT: as duas listas inteiras que passam a valer. <c>Versao</c> (ou If-Match) é obrigatória e precisa ser a atual.</summary>
public sealed record CombinacoesEntrada(List<IncompatibilidadeEntrada>? Incompatibilidades, List<DependenciaEntrada>? Dependencias, int? Versao = null)
{
    public CombinacoesEntrada Normalizar() => this with
    {
        Incompatibilidades = Incompatibilidades?.Select(i => i is null ? i! : i with { Mensagem = Normalizacao.TextoOuNulo(i.Mensagem) }).ToList(),
    };
}

public sealed record IncompatibilidadeResposta(Guid OpcaoAId, Guid OpcaoBId, string Mensagem);

public sealed record DependenciaResposta(Guid OpcaoId, Guid RequerOpcaoId);

public sealed class CombinacoesValidador : AbstractValidator<CombinacoesEntrada>
{
    public CombinacoesValidador()
    {
        RuleFor(x => x.Incompatibilidades).NotNull().WithMessage("Informe a lista de incompatibilidades (pode ser vazia).");
        RuleFor(x => x.Dependencias).NotNull().WithMessage("Informe a lista de dependências (pode ser vazia).");
        RuleFor(x => x.Incompatibilidades!).Must(l => l.All(i => i is not null)).WithMessage("Há um item vazio na lista.").When(x => x.Incompatibilidades is not null);
        RuleFor(x => x.Dependencias!).Must(l => l.All(d => d is not null)).WithMessage("Há um item vazio na lista.").When(x => x.Dependencias is not null);
        RuleForEach(x => x.Incompatibilidades).ChildRules(i =>
        {
            i.RuleFor(v => v.OpcaoAId).NotNull().WithMessage("Informe a primeira opção.");
            i.RuleFor(v => v.OpcaoBId).NotNull().WithMessage("Informe a segunda opção.");
            i.RuleFor(v => v.Mensagem).NotEmpty().WithMessage("Explique a incompatibilidade ao cliente.").MaximumLength(200);
        }).When(x => x.Incompatibilidades is null || x.Incompatibilidades.All(i => i is not null));
        RuleForEach(x => x.Dependencias).ChildRules(d =>
        {
            d.RuleFor(v => v.OpcaoId).NotNull().WithMessage("Informe a opção que depende.");
            d.RuleFor(v => v.RequerOpcaoId).NotNull().WithMessage("Informe a opção exigida.");
        }).When(x => x.Dependencias is null || x.Dependencias.All(d => d is not null));
    }
}
