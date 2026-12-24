namespace Maunz.Api.Modulos.Cadastros.Dominio;

/// <summary>Quanto o cliente pode mexer numa parte. O nome em snake_case é o valor do enum <c>permissao_parte</c>.</summary>
public enum PermissaoParte { Fixa, Lista, Livre }

/// <summary>Face da peça (enum <c>face_peca</c>).</summary>
public enum FacePeca { Frente, Verso }

/// <summary>O que a área recebe (enum <c>tipo_area</c>).</summary>
public enum TipoArea { Texto, Imagem }

/// <summary>Papel do miolo. A espessura da folha entra no cálculo da grossura do caderno.</summary>
public sealed class Papel(Guid id, string nome, short gramatura, decimal espessuraFolhaMm)
{
    public Guid Id { get; private set; } = id;
    public string Nome { get; private set; } = nome;
    public short Gramatura { get; private set; } = gramatura;
    public decimal EspessuraFolhaMm { get; private set; } = espessuraFolhaMm;
    /// <summary>Para a concorrência otimista: é o <c>xmin</c> da linha, que o PostgreSQL troca a cada gravação.</summary>
    public uint Versao { get; private set; }

    public void Atualizar(string nome, short gramatura, decimal espessuraFolhaMm)
    {
        Nome = nome;
        Gramatura = gramatura;
        EspessuraFolhaMm = espessuraFolhaMm;
    }
}

/// <summary>Medidas físicas do modelo, todas em milímetros (folhas e furos em unidades).</summary>
public sealed record MedidasModelo(decimal LarguraCapaMm, decimal AlturaCapaMm, decimal LarguraMioloMm, decimal AlturaMioloMm, short Folhas, decimal EspessuraCapaMm,
    short MaximoFuros, decimal LadoFuroMm, decimal EspacoFurosMm, decimal MargemVerticalMm, decimal MargemFuroMm, decimal ComprimentoWireoMm, decimal? SobraDobraMm);

/// <summary>Peça montada pela papelaria, ponto de partida do cliente.</summary>
public sealed class Modelo : RegistroRastreado
{
    private Modelo() { }

    public Modelo(Guid papelId, string nome, string? descricao, string tipoPeca, string encadernacao, MedidasModelo medidas, decimal precoBase, short? prazoDiasUteis, Guid? usuarioId, DateTimeOffset agora)
    {
        Preencher(papelId, nome, descricao, tipoPeca, encadernacao, medidas, precoBase, prazoDiasUteis);
        Criar(usuarioId, agora);
    }

    /// <summary>Troca os dados básicos. Quem alterou e quando o rastro do SaveChanges anota.</summary>
    public void Atualizar(Guid papelId, string nome, string? descricao, string tipoPeca, string encadernacao, MedidasModelo medidas, decimal precoBase, short? prazoDiasUteis, bool publicado, DateTimeOffset agora)
    {
        Preencher(papelId, nome, descricao, tipoPeca, encadernacao, medidas, precoBase, prazoDiasUteis);
        Publicado = publicado;
        Alterar(null, agora);
    }

    /// <summary>Partes, opções ou áreas mudaram: sobe a versão e a auditoria cita "partes".</summary>
    public void EstruturaMudou(DateTimeOffset agora)
    {
        MarcarRelacao("partes");
        Alterar(null, agora);
    }

    /// <summary>Incompatibilidades ou dependências mudaram: sobe a versão e a auditoria cita as duas listas.</summary>
    public void CombinacoesMudaram(DateTimeOffset agora)
    {
        MarcarRelacao("incompatibilidades");
        MarcarRelacao("dependencias");
        Alterar(null, agora);
    }

    public MedidasModelo Medidas() => new(LarguraCapaMm, AlturaCapaMm, LarguraMioloMm, AlturaMioloMm, Folhas, EspessuraCapaMm, MaximoFuros, LadoFuroMm,
        EspacoFurosMm, MargemVerticalMm, MargemFuroMm, ComprimentoWireoMm, SobraDobraMm);

    private void Preencher(Guid papelId, string nome, string? descricao, string tipoPeca, string encadernacao, MedidasModelo medidas, decimal precoBase, short? prazoDiasUteis)
    {
        PapelId = papelId;
        Nome = nome;
        Descricao = descricao;
        TipoPeca = tipoPeca;
        Encadernacao = encadernacao;
        PrecoBase = precoBase;
        LarguraCapaMm = medidas.LarguraCapaMm;
        AlturaCapaMm = medidas.AlturaCapaMm;
        LarguraMioloMm = medidas.LarguraMioloMm;
        AlturaMioloMm = medidas.AlturaMioloMm;
        Folhas = medidas.Folhas;
        EspessuraCapaMm = medidas.EspessuraCapaMm;
        MaximoFuros = medidas.MaximoFuros;
        LadoFuroMm = medidas.LadoFuroMm;
        EspacoFurosMm = medidas.EspacoFurosMm;
        MargemVerticalMm = medidas.MargemVerticalMm;
        MargemFuroMm = medidas.MargemFuroMm;
        ComprimentoWireoMm = medidas.ComprimentoWireoMm;
        SobraDobraMm = medidas.SobraDobraMm;
        PrazoDiasUteis = prazoDiasUteis;
    }

    public Guid PapelId { get; private set; }
    public string Nome { get; private set; } = "";
    public string? Descricao { get; private set; }
    public string TipoPeca { get; private set; } = "caderno";
    public string Encadernacao { get; private set; } = "wire-o";
    public decimal LarguraCapaMm { get; private set; }
    public decimal AlturaCapaMm { get; private set; }
    public decimal LarguraMioloMm { get; private set; }
    public decimal AlturaMioloMm { get; private set; }
    public short Folhas { get; private set; }
    public decimal EspessuraCapaMm { get; private set; }
    public short MaximoFuros { get; private set; }
    public decimal LadoFuroMm { get; private set; }
    public decimal EspacoFurosMm { get; private set; }
    public decimal MargemVerticalMm { get; private set; }
    public decimal MargemFuroMm { get; private set; }
    public decimal ComprimentoWireoMm { get; private set; }
    public decimal? SobraDobraMm { get; private set; }
    public decimal PrecoBase { get; private set; }
    public short? PrazoDiasUteis { get; private set; }
    public bool Publicado { get; private set; }
}

/// <summary>Componente do modelo e a permissão dada ao cliente.</summary>
public sealed class Parte(Guid id, Guid modeloId, string codigo, string nome, PermissaoParte permissao, bool obrigatoria, short ordem)
{
    public Guid Id { get; private set; } = id;
    public Guid ModeloId { get; private set; } = modeloId;
    public string Codigo { get; private set; } = codigo;
    public string Nome { get; private set; } = nome;
    public PermissaoParte Permissao { get; private set; } = permissao;
    public bool Obrigatoria { get; private set; } = obrigatoria;
    public short Ordem { get; private set; } = ordem;

    public void Atualizar(string codigo, string nome, PermissaoParte permissao, bool obrigatoria, short ordem)
    {
        Codigo = codigo;
        Nome = nome;
        Permissao = permissao;
        Obrigatoria = obrigatoria;
        Ordem = ordem;
    }
}

/// <summary>Alternativa cadastrada para uma parte. <c>Valor</c> é JSON (cor, espessura, diâmetro, arquivo da estampa).</summary>
public sealed class Opcao(Guid id, Guid parteId, string nome, string valor, decimal acrescimo, bool padrao, bool ativo, short ordem)
{
    public Guid Id { get; private set; } = id;
    public Guid ParteId { get; private set; } = parteId;
    public string Nome { get; private set; } = nome;
    public string Valor { get; private set; } = valor;
    public decimal Acrescimo { get; private set; } = acrescimo;
    public bool Padrao { get; private set; } = padrao;
    public bool Ativo { get; private set; } = ativo;
    public short Ordem { get; private set; } = ordem;

    public void Atualizar(string nome, string valor, decimal acrescimo, bool padrao, bool ativo, short ordem)
    {
        Nome = nome;
        Valor = valor;
        Acrescimo = acrescimo;
        Padrao = padrao;
        Ativo = ativo;
        Ordem = ordem;
    }

    /// <summary>Tira a opção do catálogo sem apagar a linha (pedidos e fichas antigos continuam apontando para ela).</summary>
    public void Desativar()
    {
        Ativo = false;
        Padrao = false;
    }
}

/// <summary>Par de opções que não pode ser usado junto. A opção A tem o menor id.</summary>
public sealed class Incompatibilidade(Guid id, Guid opcaoAId, Guid opcaoBId, string mensagem)
{
    public Guid Id { get; private set; } = id;
    public Guid OpcaoAId { get; private set; } = opcaoAId;
    public Guid OpcaoBId { get; private set; } = opcaoBId;
    public string Mensagem { get; private set; } = mensagem;
}

/// <summary>Opção que só pode ser escolhida junto com outra.</summary>
public sealed class Dependencia(Guid opcaoId, Guid requerOpcaoId)
{
    public Guid OpcaoId { get; private set; } = opcaoId;
    public Guid RequerOpcaoId { get; private set; } = requerOpcaoId;
}

/// <summary>Região da frente ou do verso que recebe textos ou imagens, com seus limites (em milímetros).</summary>
public sealed class AreaPersonalizavel(Guid id, Guid parteId, FacePeca face, TipoArea tipo, decimal xMm, decimal yMm, decimal larguraMm, decimal alturaMm,
    bool posicaoLivre, bool corLivre, short quantidadeMaxima, short? limiteCaracteres, decimal? tamanhoMinMm, decimal? tamanhoMaxMm)
{
    public Guid Id { get; private set; } = id;
    public Guid ParteId { get; private set; } = parteId;
    public FacePeca Face { get; private set; } = face;
    public TipoArea Tipo { get; private set; } = tipo;
    public decimal XMm { get; private set; } = xMm;
    public decimal YMm { get; private set; } = yMm;
    public decimal LarguraMm { get; private set; } = larguraMm;
    public decimal AlturaMm { get; private set; } = alturaMm;
    public bool PosicaoLivre { get; private set; } = posicaoLivre;
    public bool CorLivre { get; private set; } = corLivre;
    public short QuantidadeMaxima { get; private set; } = quantidadeMaxima;
    public short? LimiteCaracteres { get; private set; } = limiteCaracteres;
    public decimal? TamanhoMinMm { get; private set; } = tamanhoMinMm;
    public decimal? TamanhoMaxMm { get; private set; } = tamanhoMaxMm;

    public void Atualizar(FacePeca face, TipoArea tipo, decimal xMm, decimal yMm, decimal larguraMm, decimal alturaMm, bool posicaoLivre, bool corLivre,
        short quantidadeMaxima, short? limiteCaracteres, decimal? tamanhoMinMm, decimal? tamanhoMaxMm)
    {
        Face = face;
        Tipo = tipo;
        XMm = xMm;
        YMm = yMm;
        LarguraMm = larguraMm;
        AlturaMm = alturaMm;
        PosicaoLivre = posicaoLivre;
        CorLivre = corLivre;
        QuantidadeMaxima = quantidadeMaxima;
        LimiteCaracteres = limiteCaracteres;
        TamanhoMinMm = tamanhoMinMm;
        TamanhoMaxMm = tamanhoMaxMm;
    }
}

/// <summary>Fonte disponível para os textos.</summary>
public sealed class Fonte(Guid id, string nome, string arquivo, string licenca)
{
    public Guid Id { get; private set; } = id;
    public string Nome { get; private set; } = nome;
    public string Arquivo { get; private set; } = arquivo;
    public string Licenca { get; private set; } = licenca;
}

/// <summary>Fonte permitida numa área de texto.</summary>
public sealed class AreaFonte(Guid areaId, Guid fonteId)
{
    public Guid AreaId { get; private set; } = areaId;
    public Guid FonteId { get; private set; } = fonteId;
}
