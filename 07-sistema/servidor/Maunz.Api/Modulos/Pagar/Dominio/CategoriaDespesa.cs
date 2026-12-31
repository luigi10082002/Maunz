namespace Maunz.Api.Modulos.Pagar.Dominio;

/// <summary>Classificação das despesas. Não se apaga: desativa.</summary>
public sealed class CategoriaDespesa
{
    /// <summary>A categoria das contas geradas pelas compras (RN90). Nasce na migração; o nome pode mudar, o id não.</summary>
    public static readonly Guid DeCompras = new("0192a000-0000-7000-8000-000000000001");

    private CategoriaDespesa() { }

    public CategoriaDespesa(string nome) => Nome = nome;

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public string Nome { get; private set; } = "";
    public bool Ativo { get; private set; } = true;

    public void Atualizar(string nome, bool ativo)
    {
        Nome = nome;
        Ativo = ativo;
    }
}
