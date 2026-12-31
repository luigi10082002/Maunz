using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Modulos.Compras.Dominio;

/// <summary>Enum <c>status_compra</c>.</summary>
public enum StatusCompra { Rascunho, Enviada, RecebidaParcial, Recebida, Cancelada }

/// <summary>Pedido ao fornecedor. Nasce em rascunho; o número é dado pelo banco.</summary>
public sealed class Compra : RegistroComRastro
{
    private Compra() { }

    public Compra(Guid fornecedorId, DateOnly? previsao, string? observacao, Guid? usuarioId, DateTimeOffset agora)
    {
        FornecedorId = fornecedorId;
        Previsao = previsao;
        Observacao = observacao;
        Criar(usuarioId, agora);
    }

    public int Numero { get; private set; }
    public Guid FornecedorId { get; private set; }
    public StatusCompra Status { get; private set; } = StatusCompra.Rascunho;
    public DateOnly? Previsao { get; private set; }
    public string? Observacao { get; private set; }
    public DateTimeOffset? EnviadaEm { get; private set; }

    /// <summary>Só o rascunho muda (quem chama confere). Os itens são trocados junto, e a auditoria os cita.</summary>
    public void Atualizar(Guid fornecedorId, DateOnly? previsao, string? observacao, DateTimeOffset agora)
    {
        FornecedorId = fornecedorId;
        Previsao = previsao;
        Observacao = observacao;
        MarcarRelacao("itens");
        Alterar(null, agora);
    }

    public void Enviar(DateTimeOffset agora)
    {
        Status = StatusCompra.Enviada;
        EnviadaEm = agora;
        Alterar(null, agora);
    }

    /// <summary>Chegou material, em parte ou tudo.</summary>
    public void Receber(bool tudo, DateTimeOffset agora)
    {
        Status = tudo ? StatusCompra.Recebida : StatusCompra.RecebidaParcial;
        MarcarRelacao("recebimentos");
        Alterar(null, agora);
    }

    /// <summary>Deixa de esperar o que falta (RN79); o que já chegou continua no estoque. O motivo fica na observação.</summary>
    public void Cancelar(string motivo, DateTimeOffset agora)
    {
        Status = StatusCompra.Cancelada;
        var linha = $"Cancelada: {motivo}";
        Observacao = Observacao is null ? linha : $"{Observacao}\n{linha}";
        Alterar(null, agora);
    }
}
