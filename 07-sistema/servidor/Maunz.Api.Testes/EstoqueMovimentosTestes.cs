using System.Net;
using System.Net.Http.Json;
using Maunz.Api.Modulos.Compras.Dominio;
using Maunz.Api.Modulos.Estoque.Entrega;
using Maunz.Api.Testes.Apoio;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Testes;

/// <summary>Saídas, perdas, sobras e estorno (CA127, CA128).</summary>
public sealed partial class EstoqueTestes
{
    private Task<HttpResponseMessage> LancarAsync(Guid insumo, string tipo, decimal quantidade, string? observacao = "Uso", string? chave = null)
    {
        var envio = new HttpRequestMessage(HttpMethod.Post, $"{Estoque}/{insumo}/movimentos")
        {
            Content = JsonContent.Create(new MovimentoEntrada(tipo, quantidade, observacao)),
        };
        envio.Headers.Add("Idempotency-Key", chave ?? Guid.NewGuid().ToString());
        return _estoque.SendAsync(envio);
    }

    private Task<HttpResponseMessage> EstornarAsync(Guid movimento, string? motivo = "Lançado errado") =>
        _estoque.PostAsJsonAsync($"{Estoque}/movimentos/{movimento}/estorno", new EstornoDeMovimentoEntrada(motivo));

    private static Task<MovimentoResposta> CriadoAsync(HttpResponseMessage resposta) =>
        CenarioDePedido.LerAsync<MovimentoResposta>(resposta, HttpStatusCode.Created);

    private Task<decimal> SaldoDoBancoAsync(Guid insumo) =>
        _api.NoBancoAsync(b => b.MovimentosEstoque.Where(m => m.InsumoId == insumo).SumAsync(m => m.Quantidade));

    private static async Task CampoAsync(HttpResponseMessage resposta, string campo)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
        Assert.Contains($"\"{campo}\"", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task saida_maior_que_saldo_422()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 2m));

        await CampoAsync(await LancarAsync(fita, "saida_manual", 2.001m), "quantidade");
        await CampoAsync(await LancarAsync(fita, "perda", 3m), "quantidade");
        foreach (var (tipo, quantidade, campo) in new[] { ("ajuste", 1m, "tipo"), ("sobra", 0m, "quantidade"), ("sobra", 1.0001m, "quantidade") })
            await CampoAsync(await LancarAsync(fita, tipo, quantidade), campo);
        await CampoAsync(await LancarAsync(fita, "saida_manual", 1m, " "), "observacao");
        Assert.Equal(HttpStatusCode.NotFound, (await LancarAsync(Guid.NewGuid(), "sobra", 1m)).StatusCode);

        var saida = await CriadoAsync(await LancarAsync(fita, "saida_manual", 2m, " Devolvido ao fornecedor "));
        Assert.Equal(("saida_manual", -2m, "Devolvido ao fornecedor", "Eva"), (saida.Tipo, saida.Quantidade, saida.Observacao, saida.CriadoPor));
        Assert.Equal(1m, (await CriadoAsync(await LancarAsync(fita, "sobra", 1m, null))).Quantidade);
        Assert.Equal(1m, await SaldoDoBancoAsync(fita));
    }

    [Fact]
    public async Task duas_saidas_simultaneas()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 3m));

        var respostas = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => LancarAsync(fita, "saida_manual", 2m)));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(5, respostas.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity));
        Assert.Equal(1m, await SaldoDoBancoAsync(fita));
    }

    [Fact]
    public async Task perda_sem_motivo_422()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 3m));

        await CampoAsync(await LancarAsync(fita, "perda", 1m, null), "observacao");
        Assert.Equal(-1m, (await CriadoAsync(await LancarAsync(fita, "perda", 1m, "Molhou"))).Quantidade);
    }

    [Fact]
    public async Task idempotente()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 2m));
        var cola = await InsumoAsync("Cola", 0m, (TipoMovimento.EntradaCompra, 2m));

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => LancarAsync(fita, "saida_manual", 2m, "Uso", "k1")));
        var ids = new List<Guid>();
        foreach (var resposta in respostas) ids.Add((await CriadoAsync(resposta)).Id);

        Assert.Single(ids.Distinct());
        Assert.Equal(0m, await SaldoDoBancoAsync(fita));
        Assert.Equal(HttpStatusCode.Conflict, (await LancarAsync(fita, "saida_manual", 1m, "Uso", "k1")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await LancarAsync(cola, "saida_manual", 2m, "Uso", "k1")).StatusCode);
        await CampoAsync(await LancarAsync(fita, "sobra", 1m, null, new string('k', 65)), "chaveIdempotencia");
    }

    [Fact]
    public async Task estorno_devolve_saldo()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 5m));
        var perda = await CriadoAsync(await LancarAsync(fita, "perda", 2m, "Molhou"));

        await CampoAsync(await EstornarAsync(perda.Id, " "), "motivo");
        var estorno = await CriadoAsync(await EstornarAsync(perda.Id));

        Assert.Equal(("estorno", 2m, perda.Id, "Lançado errado"), (estorno.Tipo, estorno.Quantidade, estorno.EstornaId, estorno.Observacao));
        Assert.Equal(5m, await SaldoDoBancoAsync(fita));
        Assert.Equal(HttpStatusCode.Conflict, (await EstornarAsync(estorno.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EstornarAsync(Guid.NewGuid())).StatusCode);

        // A sobra já usada não se desfaz: o saldo ficaria negativo.
        var sobra = await CriadoAsync(await LancarAsync(fita, "sobra", 1m, null));
        await CriadoAsync(await LancarAsync(fita, "saida_manual", 6m));
        Assert.Equal(HttpStatusCode.Conflict, (await EstornarAsync(sobra.Id)).StatusCode);
        Assert.Equal(0m, await SaldoDoBancoAsync(fita));
    }

    [Fact]
    public async Task estorno_duas_vezes_409()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 5m));
        var saida = await CriadoAsync(await LancarAsync(fita, "saida_manual", 2m));

        var juntas = await Task.WhenAll(EstornarAsync(saida.Id), EstornarAsync(saida.Id));

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], juntas.Select(r => r.StatusCode).Order());
        Assert.Equal(HttpStatusCode.Conflict, (await EstornarAsync(saida.Id)).StatusCode);
        Assert.Equal(5m, await SaldoDoBancoAsync(fita));
    }

    [Fact]
    public async Task entrada_de_compra_nao_estorna_por_aqui()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 5m));
        var entrada = Assert.Single((await ExtratoAsync(fita)).Itens);

        Assert.Equal(HttpStatusCode.Conflict, (await EstornarAsync(entrada.Id)).StatusCode);
        Assert.Equal(5m, await SaldoDoBancoAsync(fita));
    }

    [Fact]
    public async Task extrato_sem_papelaria()
    {
        var fita = await InsumoAsync("Fita", 0m, (TipoMovimento.EntradaCompra, 5m));
        await _api.NoBancoAsync(b => b.Database.ExecuteSqlAsync($"DELETE FROM papelaria"));

        Assert.Single((await ExtratoAsync(fita, "de=2026-12-20")).Itens);
    }
}
