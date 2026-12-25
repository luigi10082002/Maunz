using MailKit.Security;

namespace Maunz.Api.Modulos.Avisos;

/// <summary>Seção <c>Email</c> da configuração. Sem <c>Servidor</c>, os avisos ficam na fila.</summary>
public sealed class OpcoesEmail
{
    public string Servidor { get; set; } = "";
    public int Porta { get; set; } = 25;
    public SecureSocketOptions Seguranca { get; set; } = SecureSocketOptions.Auto;
    public string Usuario { get; set; } = "";
    public string Senha { get; set; } = "";
    public string Remetente { get; set; } = "";
    /// <summary>Endereço do sistema, citado no rodapé do e-mail; opcional.</summary>
    public string EnderecoDoSite { get; set; } = "";
}
