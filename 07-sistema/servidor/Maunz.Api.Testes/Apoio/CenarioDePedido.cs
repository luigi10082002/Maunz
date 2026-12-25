using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Maunz.Api.Modulos.Pedidos.Entrega;

namespace Maunz.Api.Testes.Apoio;

/// <summary>Um modelo publicado com uma parte de duas opções (preta, sem acréscimo, e azul, com R$ 6).</summary>
public sealed record CenarioDePedido(Guid Modelo, Guid Preto, Guid Azul)
{
    public ItemEntrada Item(int quantidade = 1) => new(Modelo, quantidade, [Azul]);

    public static async Task<CenarioDePedido> SemearAsync(ApiFactory api) => await api.NoBancoAsync(async b =>
    {
        var agora = DateTimeOffset.UtcNow;
        var papel = new Papel(Guid.NewGuid(), "Sulfite 90 g", 90, 0.11m);
        var medidas = new MedidasModelo(145m, 215m, 140m, 210m, 96, 1.9m, 16, 8m, 2.5m, 20m, 3m, 190m, 10m);
        var modelo = new Modelo(papel.Id, "A5", null, "caderno", "wire-o", medidas, 74m, 7, null, agora);
        modelo.Atualizar(papel.Id, "A5", null, "caderno", "wire-o", medidas, 74m, 7, true, agora);
        var parte = new Parte(Guid.NewGuid(), modelo.Id, "elastico", "Elástico", PermissaoParte.Lista, true, 1);
        var preto = new Opcao(Guid.NewGuid(), parte.Id, "Preto", "{}", 0m, true, true, 1);
        var azul = new Opcao(Guid.NewGuid(), parte.Id, "Azul", "{}", 6m, false, true, 2);
        b.AddRange(papel, modelo, parte, preto, azul, new FichaTecnica(modelo.Id, 1, true, null, null, agora));
        await b.SaveChangesAsync();
        return new CenarioDePedido(modelo.Id, preto.Id, azul.Id);
    });

    public static async Task<T> LerAsync<T>(HttpResponseMessage resposta, HttpStatusCode esperado = HttpStatusCode.OK)
    {
        Assert.True(resposta.StatusCode == esperado, $"{resposta.StatusCode}: {await resposta.Content.ReadAsStringAsync()}");
        return (await resposta.Content.ReadFromJsonAsync<T>())!;
    }
}
