namespace Maunz.Api.Modulos.Receber.Dominio;

/// <summary>Forma que a papelaria aceita. As linhas nascem na migração; aqui só se liga, desliga e muda o parcelamento.</summary>
public sealed class FormaPagamento
{
    public const short MaximoDeParcelas = 24;

    private FormaPagamento() { }

    public FormaRecebimento Forma { get; private set; }
    public string Nome { get; private set; } = "";
    public bool Ativo { get; private set; } = true;
    public short MaximoParcelas { get; private set; } = 1;
    /// <summary>O <c>xmin</c> da linha, para a concorrência otimista.</summary>
    public uint Versao { get; private set; }

    /// <summary>Só o cartão de crédito parcela.</summary>
    public static bool Parcela(FormaRecebimento forma) => forma == FormaRecebimento.CartaoCredito;

    public void Atualizar(bool ativo, short maximoParcelas)
    {
        Ativo = ativo;
        MaximoParcelas = maximoParcelas;
    }
}
