using FluentValidation;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>Medidas do modelo em milímetros (folhas e furos em unidades). Tudo é obrigatório, menos a sobra da dobra.</summary>
public sealed record MedidasEntrada(decimal? LarguraCapaMm, decimal? AlturaCapaMm, decimal? LarguraMioloMm, decimal? AlturaMioloMm, short? Folhas, decimal? EspessuraCapaMm,
    short? MaximoFuros, decimal? LadoFuroMm, decimal? EspacoFurosMm, decimal? MargemVerticalMm, decimal? MargemFuroMm, decimal? ComprimentoWireoMm, decimal? SobraDobraMm)
{
    /// <summary>As medidas já validadas.</summary>
    public MedidasModelo Ler() => new(LarguraCapaMm!.Value, AlturaCapaMm!.Value, LarguraMioloMm!.Value, AlturaMioloMm!.Value, Folhas!.Value, EspessuraCapaMm!.Value,
        MaximoFuros!.Value, LadoFuroMm!.Value, EspacoFurosMm!.Value, MargemVerticalMm!.Value, MargemFuroMm!.Value, ComprimentoWireoMm!.Value, SobraDobraMm);
}

/// <summary>Corpo do POST e do PATCH. No POST o modelo nasce em rascunho e <c>Publicado</c> é ignorado; no PATCH, sem <c>Publicado</c> o estado continua.</summary>
public sealed record ModeloEntrada(string? Nome, string? Descricao, string? TipoPeca, string? Encadernacao, Guid? PapelId, MedidasEntrada? Medidas,
    decimal? PrecoBase, short? PrazoDiasUteis, bool? Publicado = null, int? Versao = null)
{
    public ModeloEntrada Normalizar() => this with
    {
        Nome = Normalizacao.TextoOuNulo(Nome),
        Descricao = Normalizacao.TextoOuNulo(Descricao),
        TipoPeca = Normalizacao.TextoOuNulo(TipoPeca) ?? "caderno",
        Encadernacao = Normalizacao.TextoOuNulo(Encadernacao) ?? "wire-o",
    };
}

/// <summary>Linha da lista do catálogo.</summary>
public sealed record ModeloResumo(Guid Id, string Nome, string? Descricao, string TipoPeca, string Encadernacao, decimal PrecoBase, short? PrazoDiasUteis, bool Publicado, int Versao)
{
    public static ModeloResumo De(Modelo m) => new(m.Id, m.Nome, m.Descricao, m.TipoPeca, m.Encadernacao, m.PrecoBase, m.PrazoDiasUteis, m.Publicado, m.Versao);
}

/// <summary>O papel do miolo, como o personalizador precisa: sem versão e sem nada do estoque.</summary>
public sealed record PapelDoModelo(Guid Id, string Nome, short Gramatura, decimal EspessuraFolhaMm);

/// <summary>O modelo com toda a estrutura (partes, opções, áreas e combinações), o papel do miolo e as fontes das áreas de texto.</summary>
public sealed record ModeloResposta(Guid Id, string Nome, string? Descricao, string TipoPeca, string Encadernacao, Guid PapelId, MedidasModelo Medidas, decimal PrecoBase,
    short? PrazoDiasUteis, bool Publicado, int Versao, DateTimeOffset CriadoEm, DateTimeOffset AtualizadoEm,
    IReadOnlyList<ParteResposta> Partes, IReadOnlyList<IncompatibilidadeResposta> Incompatibilidades, IReadOnlyList<DependenciaResposta> Dependencias,
    PapelDoModelo Papel, IReadOnlyList<FonteResposta> Fontes)
{
    public static ModeloResposta De(Modelo m, IReadOnlyList<ParteResposta> partes, IReadOnlyList<IncompatibilidadeResposta> incompatibilidades, IReadOnlyList<DependenciaResposta> dependencias,
        PapelDoModelo papel, IReadOnlyList<FonteResposta> fontes) =>
        new(m.Id, m.Nome, m.Descricao, m.TipoPeca, m.Encadernacao, m.PapelId, m.Medidas(), m.PrecoBase, m.PrazoDiasUteis, m.Publicado, m.Versao, m.CriadoEm, m.AtualizadoEm,
            partes, incompatibilidades, dependencias, papel, fontes);
}

/// <summary>Regras do modelo. Valida a entrada já normalizada; as colunas seguem o esquema (precisão e sinal).</summary>
public sealed class ModeloValidador : AbstractValidator<ModeloEntrada>
{
    public ModeloValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().WithMessage("Informe o nome.").MaximumLength(120);
        RuleFor(x => x.TipoPeca).MaximumLength(30);
        RuleFor(x => x.Encadernacao).MaximumLength(30);
        RuleFor(x => x.PapelId).NotNull().WithMessage("Informe o papel do miolo.");
        RuleFor(x => x.PrecoBase).NotNull().WithMessage("Informe o preço base.")
            .GreaterThanOrEqualTo(0m).WithMessage("O preço não pode ser negativo.")
            .PrecisionScale(12, 2, false).WithMessage("O preço aceita até 10 dígitos e 2 casas decimais.");
        RuleFor(x => x.PrazoDiasUteis).GreaterThan((short)0).WithMessage("O prazo precisa de ao menos 1 dia útil.");
        RuleFor(x => x.Medidas).NotNull().WithMessage("Informe as medidas.").SetValidator(new MedidasValidador()!);
    }
}

public sealed class MedidasValidador : AbstractValidator<MedidasEntrada>
{
    public MedidasValidador()
    {
        Positiva(x => x.LarguraCapaMm, 6, 2, "A largura da capa");
        Positiva(x => x.AlturaCapaMm, 6, 2, "A altura da capa");
        Positiva(x => x.LarguraMioloMm, 6, 2, "A largura do miolo");
        Positiva(x => x.AlturaMioloMm, 6, 2, "A altura do miolo");
        Positiva(x => x.EspessuraCapaMm, 5, 2, "A espessura da capa");
        Positiva(x => x.LadoFuroMm, 4, 2, "O lado do furo");
        Positiva(x => x.EspacoFurosMm, 5, 2, "O espaço entre furos");
        Positiva(x => x.MargemFuroMm, 4, 2, "A margem do furo");
        Positiva(x => x.ComprimentoWireoMm, 6, 2, "O comprimento do wire-o");
        Positiva(x => x.MargemVerticalMm, 5, 2, "A margem vertical", zeroPermitido: true);
        RuleFor(x => x.LarguraMioloMm).LessThanOrEqualTo(x => x.LarguraCapaMm).WithMessage("O miolo não pode ser mais largo que a capa.").When(x => x.LarguraCapaMm is not null);
        RuleFor(x => x.AlturaMioloMm).LessThanOrEqualTo(x => x.AlturaCapaMm).WithMessage("O miolo não pode ser mais alto que a capa.").When(x => x.AlturaCapaMm is not null);
        RuleFor(x => x.SobraDobraMm).GreaterThanOrEqualTo(0m).WithMessage("A sobra da dobra não pode ser negativa.")
            .PrecisionScale(5, 2, false).WithMessage("A sobra da dobra aceita até 3 dígitos e 2 casas decimais.");
        RuleFor(x => x.Folhas).NotNull().WithMessage("Informe as folhas.").GreaterThan((short)0).WithMessage("As folhas precisam ser mais que zero.");
        RuleFor(x => x.MaximoFuros).NotNull().WithMessage("Informe o máximo de furos.").GreaterThan((short)0).WithMessage("O máximo de furos precisa ser mais que zero.");
    }

    private void Positiva(System.Linq.Expressions.Expression<Func<MedidasEntrada, decimal?>> campo, int precisao, int escala, string nome, bool zeroPermitido = false)
    {
        var regra = RuleFor(campo).NotNull().WithMessage($"{nome} é {(nome.StartsWith("A ") ? "obrigatória" : "obrigatório")}.");
        if (zeroPermitido) regra.GreaterThanOrEqualTo(0m).WithMessage($"{nome} não pode ser {(nome.StartsWith("A ") ? "negativa" : "negativo")}.");
        else regra.GreaterThan(0m).WithMessage($"{nome} precisa ser maior que zero.");
        regra.PrecisionScale(precisao, escala, false).WithMessage($"{nome} aceita até {precisao - escala} dígitos inteiros e {escala} casas decimais.");
    }
}
