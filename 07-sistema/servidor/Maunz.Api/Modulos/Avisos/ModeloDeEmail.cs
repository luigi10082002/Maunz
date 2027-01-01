namespace Maunz.Api.Modulos.Avisos;

/// <summary>Texto dos avisos. Só o número do pedido e o que houve: nome, valores e motivo ficam no sistema (cap. 13).</summary>
public static class ModeloDeEmail
{
    public static (string Assunto, string Corpo) Montar(string tipo, int? pedido, string papelaria, string enderecoDoSite)
    {
        var frase = tipo switch
        {
            "pedido_enviado" => "foi enviado e espera a avaliação",
            "pedido_devolvido" => "voltou para ajustes",
            "pedido_aceito" => "foi aceito",
            "pedido_cancelado" => "foi cancelado",
            "recebimento_registrado" => "teve um pagamento registrado",
            "sinal_pago" => "teve o sinal confirmado",
            "lembrete_sinal" => "continua aguardando o sinal",
            "pedido_em_producao" => "entrou em produção",
            "pedido_pronto" => "está pronto",
            "pedido_entregue" => "foi entregue",
            "entrega_remarcada" => "teve a entrega remarcada",
            "solicitacao_criada" => "recebeu uma solicitação",
            "solicitacao_respondida" => "teve a solicitação respondida",
            "solicitacao_confirmada" => "teve a proposta confirmada",
            "solicitacao_recusada" => "teve a proposta recusada",
            _ => "foi atualizado",
        };
        var assunto = $"{(pedido is null ? "Seu pedido" : $"Pedido nº {pedido}")} {frase}";
        var onde = string.IsNullOrWhiteSpace(enderecoDoSite) ? "Entre no sistema para ver os detalhes." : $"Veja os detalhes em {enderecoDoSite}";
        return (assunto, $"Olá!\n\n{assunto}.\n{onde}\n\n{papelaria}\n");
    }
}
