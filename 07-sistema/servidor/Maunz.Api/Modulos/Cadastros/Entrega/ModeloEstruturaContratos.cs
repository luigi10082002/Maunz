using System.Text.Json;
using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>Alternativa de uma parte. O id preserva a opção que já existe; sem id, é nova. <c>Valor</c> é o JSON da opção (cor, espessura, estampa...).</summary>
public sealed record OpcaoEntrada(Guid? Id, string? Nome, JsonElement? Valor, decimal? Acrescimo, bool Padrao, bool? Ativo = null);

/// <summary>Região personalizável da parte (uma por parte). <c>Fontes</c> só vale para área de texto.</summary>
public sealed record AreaEntrada(string? Face, string? Tipo, decimal? XMm, decimal? YMm, decimal? LarguraMm, decimal? AlturaMm, bool PosicaoLivre, bool CorLivre,
    short? QuantidadeMaxima, short? LimiteCaracteres, decimal? TamanhoMinMm, decimal? TamanhoMaxMm, List<Guid>? Fontes);

/// <summary>Uma parte com as opções e a área. A ordem das listas vira a ordem na tela.</summary>
public sealed record ParteEntrada(Guid? Id, string? Codigo, string? Nome, string? Permissao, bool Obrigatoria, List<OpcaoEntrada>? Opcoes, AreaEntrada? Area)
{
    public PermissaoParte LerPermissao() => Estrutura.LerEnum<PermissaoParte>(Permissao)!.Value;
}

/// <summary>Corpo do PUT: a estrutura inteira que passa a valer. <c>Versao</c> (ou If-Match) é obrigatória e precisa ser a atual.</summary>
public sealed record PartesEntrada(List<ParteEntrada>? Partes, int? Versao = null)
{
    public PartesEntrada Normalizar() => this with
    {
        Partes = Partes?.Select(p => p is null ? p! : p with
        {
            Codigo = Normalizacao.TextoOuNulo(p.Codigo),
            Nome = Normalizacao.TextoOuNulo(p.Nome),
            Opcoes = p.Opcoes?.Select(o => o is null ? o! : o with { Nome = Normalizacao.TextoOuNulo(o.Nome) }).ToList(),
        }).ToList(),
    };
}

public sealed record OpcaoResposta(Guid Id, string Nome, JsonElement Valor, decimal Acrescimo, bool Padrao, bool Ativo);

public sealed record AreaResposta(Guid Id, string Face, string Tipo, decimal XMm, decimal YMm, decimal LarguraMm, decimal AlturaMm, bool PosicaoLivre, bool CorLivre,
    short QuantidadeMaxima, short? LimiteCaracteres, decimal? TamanhoMinMm, decimal? TamanhoMaxMm, IReadOnlyList<Guid> Fontes);

public sealed record ParteResposta(Guid Id, string Codigo, string Nome, string Permissao, bool Obrigatoria, IReadOnlyList<OpcaoResposta> Opcoes, AreaResposta? Area);

public static class Estrutura
{
    public static T? LerEnum<T>(string? texto) where T : struct, Enum =>
        Enum.GetValues<T>().Cast<T?>().FirstOrDefault(e => string.Equals(e.ToString(), texto, StringComparison.OrdinalIgnoreCase));

    public static string Texto<T>(T valor) where T : struct, Enum => valor.ToString().ToLowerInvariant();
}

/// <summary>Regras da estrutura que não dependem do banco. Ids que não existem, fontes e a área caber na capa são conferidos na rota.</summary>
public sealed class PartesValidador : AbstractValidator<PartesEntrada>
{
    public PartesValidador()
    {
        RuleFor(x => x.Partes).NotNull().WithMessage("Informe a lista de partes (pode ser vazia).");
        RuleFor(x => x.Partes!).Must(SemItensVazios).WithMessage("Há um item vazio na lista de partes ou de opções.").When(x => x.Partes is not null);
        When(x => x.Partes is null || SemItensVazios(x.Partes), () =>
        {
        RuleFor(x => x.Partes!).Must(l => Repetidos(l.Select(p => p.Codigo?.ToLowerInvariant())) == 0).WithMessage("O mesmo código de parte aparece mais de uma vez.")
            .Must(l => Repetidos(l.Select(p => p.Id)) == 0 && Repetidos(l.SelectMany(p => p.Opcoes ?? []).Select(o => o.Id)) == 0).WithMessage("O mesmo id aparece mais de uma vez.")
            .When(x => x.Partes is not null);
        RuleForEach(x => x.Partes).ChildRules(p =>
        {
            p.RuleFor(v => v.Codigo).NotEmpty().WithMessage("Informe o código.").MaximumLength(30);
            p.RuleFor(v => v.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(60);
            p.RuleFor(v => v.Permissao).Must(t => Estrutura.LerEnum<PermissaoParte>(t) is not null).WithMessage("Use fixa, lista ou livre.");
            p.RuleFor(v => v.Opcoes!).Must(l => l.Count(o => o.Padrao) <= 1).WithMessage("Só uma opção pode ser a padrão.")
                .Must(l => l.All(o => !o.Padrao || o.Ativo != false)).WithMessage("A opção padrão precisa estar ativa.")
                .When(v => v.Opcoes is not null);
            p.RuleForEach(v => v.Opcoes).ChildRules(o =>
            {
                o.RuleFor(v => v.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(80);
                o.RuleFor(v => v.Valor).Must(j => j is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) }).WithMessage((o, _) => $"Falta dizer como a opção \"{o.Nome}\" aparece no 3D.");
                o.RuleFor(v => v.Acrescimo).PrecisionScale(12, 2, false).WithMessage("O acréscimo aceita até 10 dígitos e 2 casas decimais.");
            });
            p.RuleFor(v => v).Custom((parte, contexto) => ConferirAparencia(parte, contexto));
            p.RuleFor(v => v.Area).SetValidator(new AreaValidador()!);
        });
        });
    }

    private static void ConferirAparencia(ParteEntrada parte, ValidationContext<ParteEntrada> contexto)
    {
        var opcoes = parte.Opcoes ?? [];
        for (var j = 0; j < opcoes.Count; j++)
            if (opcoes[j].Valor is { ValueKind: not (JsonValueKind.Null or JsonValueKind.Undefined) } valor
                && !ValorOpcao.Normalizar(parte.Codigo ?? "", valor, out _, out var esperado))
                contexto.AddFailure($"Opcoes[{j}].Valor", $"A opção \"{opcoes[j].Nome}\" não diz como aparece no 3D. {esperado}");
    }

    private static bool SemItensVazios(List<ParteEntrada> partes) => partes.All(p => p is not null && (p.Opcoes is null || p.Opcoes.All(o => o is not null)));

    private static int Repetidos<T>(IEnumerable<T?> itens) =>
        itens.Where(i => i is not null).GroupBy(i => i).Count(g => g.Count() > 1);
}

public sealed class AreaValidador : AbstractValidator<AreaEntrada>
{
    public AreaValidador()
    {
        RuleFor(x => x.Face).Must(t => Estrutura.LerEnum<FacePeca>(t) is not null).WithMessage("Use frente ou verso.");
        RuleFor(x => x.Tipo).Must(t => Estrutura.LerEnum<TipoArea>(t) is not null).WithMessage("Use texto ou imagem.");
        Medida(x => x.XMm, "O início horizontal", zeroPermitido: true);
        Medida(x => x.YMm, "O início vertical", zeroPermitido: true);
        Medida(x => x.LarguraMm, "A largura");
        Medida(x => x.AlturaMm, "A altura");
        RuleFor(x => x.QuantidadeMaxima).GreaterThan((short)0).WithMessage("A quantidade máxima precisa ser mais que zero.");
        RuleFor(x => x.LimiteCaracteres).GreaterThan((short)0).WithMessage("O limite de letras precisa ser mais que zero.");
        RuleFor(x => x.TamanhoMinMm).GreaterThan(0m).WithMessage("O tamanho mínimo precisa ser maior que zero.").PrecisionScale(5, 2, false).WithMessage("O tamanho aceita até 3 dígitos e 2 casas decimais.");
        RuleFor(x => x.TamanhoMaxMm).GreaterThan(0m).WithMessage("O tamanho máximo precisa ser maior que zero.").PrecisionScale(5, 2, false).WithMessage("O tamanho aceita até 3 dígitos e 2 casas decimais.");
        RuleFor(x => x.TamanhoMaxMm).GreaterThanOrEqualTo(x => x.TamanhoMinMm).WithMessage("O tamanho máximo não pode ser menor que o mínimo.")
            .When(x => x.TamanhoMinMm is not null && x.TamanhoMaxMm is not null);
        RuleFor(x => x.Fontes!).Must(l => l.Distinct().Count() == l.Count).WithMessage("A mesma fonte aparece mais de uma vez.").When(x => x.Fontes is not null);
        RuleFor(x => x.Fontes).Must(l => l is not { Count: > 0 }).WithMessage("Fontes só valem para área de texto.")
            .When(x => Estrutura.LerEnum<TipoArea>(x.Tipo) == TipoArea.Imagem);
    }

    private void Medida(System.Linq.Expressions.Expression<Func<AreaEntrada, decimal?>> campo, string nome, bool zeroPermitido = false)
    {
        var regra = RuleFor(campo).NotNull().WithMessage($"{nome} é {(nome.StartsWith("A ") ? "obrigatória" : "obrigatório")}.");
        if (zeroPermitido) regra.GreaterThanOrEqualTo(0m).WithMessage($"{nome} não pode ser {(nome.StartsWith("A ") ? "negativa" : "negativo")}.");
        else regra.GreaterThan(0m).WithMessage($"{nome} precisa ser maior que zero.");
        regra.PrecisionScale(6, 2, false).WithMessage($"{nome} aceita até 4 dígitos inteiros e 2 casas decimais.");
    }
}
