namespace Maunz.Api.Modulos.Usuarios.Dominio;

/// <summary>Configuração da papelaria: uma única linha, criada pela migração com valores neutros e preenchida pela própria papelaria.</summary>
public sealed class Papelaria
{
    private Papelaria() { }

    public short Id { get; private set; } = 1;
    public string Nome { get; private set; } = "";
    public string? Telefone { get; private set; }
    public decimal PercentualSinal { get; private set; } = 50;
    public short? DiasRetencaoFoto { get; private set; }
    public short AnosRetencaoFinanceiro { get; private set; } = 5;
    public short DiasLembreteSinal { get; private set; } = 3;
    public short VersaoTermos { get; private set; } = 1;
    public string TextoConfirmacao { get; private set; } = "";
    /// <summary>Regras de cancelamento que o cliente aceita (RN63); vazio até a papelaria escrever.</summary>
    public string TextoTermos { get; private set; } = "";
    /// <summary>Política de privacidade, texto livre; vazio enquanto não for publicada.</summary>
    public string TextoPrivacidade { get; private set; } = "";
    public const string FusoPadrao = "America/Sao_Paulo";

    /// <summary>Fuso IANA em que a papelaria conta os dias.</summary>
    public string Fuso { get; private set; } = FusoPadrao;
    /// <summary>Tema do site em JSON (<see cref="FormatoDoTema"/>); nulo é o neutro.</summary>
    public string? Tema { get; private set; }
    /// <summary>Chave do logotipo no armazenamento.</summary>
    public string? LogoChave { get; private set; }
    /// <summary>O <c>xmin</c> da linha, para a concorrência otimista.</summary>
    public uint Versao { get; private set; }

    public void Atualizar(string nome, string? telefone, decimal percentualSinal, short? diasRetencaoFoto, short anosRetencaoFinanceiro,
        short diasLembreteSinal, string textoConfirmacao, string fuso, string textoTermos, string textoPrivacidade)
    {
        // Texto novo é versão nova: quem ainda não pagou o sinal pode aceitar de novo (RN63).
        if (textoTermos != TextoTermos)
        {
            TextoTermos = textoTermos;
            VersaoTermos++;
        }
        TextoPrivacidade = textoPrivacidade;
        Fuso = fuso;
        Nome = nome;
        Telefone = telefone;
        PercentualSinal = percentualSinal;
        DiasRetencaoFoto = diasRetencaoFoto;
        AnosRetencaoFinanceiro = anosRetencaoFinanceiro;
        DiasLembreteSinal = diasLembreteSinal;
        TextoConfirmacao = textoConfirmacao;
    }

    public void TrocarTema(string? tema, string? logoChave)
    {
        Tema = tema;
        LogoChave = logoChave;
    }

    public static bool FusoValido(string fuso) => TimeZoneInfo.TryFindSystemTimeZoneById(fuso, out var zona) && zona.HasIanaId;

    /// <summary>A data de agora no calendário da papelaria: é a das datas de negócio (entrega, vencimento).</summary>
    public DateOnly Hoje(DateTimeOffset agora) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(agora, TimeZoneInfo.FindSystemTimeZoneById(Fuso)).DateTime);
}
