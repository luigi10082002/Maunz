namespace Maunz.Api.Modulos.Usuarios.Dominio;

/// <summary>Configuração da papelaria: uma única linha, preenchida pela própria papelaria.</summary>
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
}
