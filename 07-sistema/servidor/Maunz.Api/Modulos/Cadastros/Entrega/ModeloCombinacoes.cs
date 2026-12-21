using FluentValidation;
using Maunz.Api.Infra.Banco;
using Maunz.Api.Infra.Entrega;
using Maunz.Api.Modulos.Cadastros.Dominio;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Maunz.Api.Modulos.Cadastros.Entrega;

/// <summary>PUT das incompatibilidades e dependências entre opções. As regras do grafo estão em <see cref="CombinacoesModelo"/>.</summary>
public static class ModeloCombinacoes
{
    public static async Task<IResult> Substituir(Guid id, CombinacoesEntrada corpo, [FromHeader(Name = "If-Match")] string? seNaoMudou,
        IValidator<CombinacoesEntrada> validador, MaunzDbContext banco, TimeProvider relogio, CancellationToken ct)
    {
        var dados = corpo.Normalizar();
        var validacao = await validador.ValidateAsync(dados, ct);
        var versao = CadastroComum.LerVersao(seNaoMudou) ?? dados.Versao;
        if (versao is null) validacao.Errors.Add(new("versao", "Informe a versão atual (If-Match ou campo versao)."));
        if (validacao.Errors.Count > 0) return Respostas.Invalido(validacao);

        var modelo = await banco.Modelos.SingleOrDefaultAsync(m => m.Id == id, ct);
        if (modelo is null) return Results.Problem(title: "Modelo não encontrado.", statusCode: StatusCodes.Status404NotFound);
        banco.Entry(modelo).Property(m => m.Versao).OriginalValue = versao!.Value;
        if (modelo.Versao != versao.Value) return Respostas.VersaoAntiga();

        var opcoes = await (from o in banco.Opcoes join p in banco.Partes on o.ParteId equals p.Id where p.ModeloId == id select o.Id).ToListAsync(ct);
        var incompatibilidades = dados.Incompatibilidades!.Select(i => new IncompatibilidadeProposta(i.OpcaoAId!.Value, i.OpcaoBId!.Value, i.Mensagem!)).ToList();
        var dependencias = dados.Dependencias!.Select(d => new DependenciaProposta(d.OpcaoId!.Value, d.RequerOpcaoId!.Value)).ToList();
        var erros = CombinacoesModelo.Validar(opcoes.ToHashSet(), incompatibilidades, dependencias);
        if (erros.Count > 0) return Respostas.Invalido(ModeloEstrutura.Falhas(erros));

        // Apaga e regrava na mesma transação; a versão do modelo serve de trava contra dois PUTs ao mesmo tempo.
        await using var transacao = await banco.Database.BeginTransactionAsync(ct);
        try
        {
            await banco.Incompatibilidades.Where(i => opcoes.Contains(i.OpcaoAId)).ExecuteDeleteAsync(ct);
            await banco.Dependencias.Where(d => opcoes.Contains(d.OpcaoId)).ExecuteDeleteAsync(ct);
            banco.Incompatibilidades.AddRange(incompatibilidades.Select(i =>
            {
                var (a, b) = CombinacoesModelo.Ordenar(i.OpcaoAId, i.OpcaoBId);
                return new Incompatibilidade(Guid.CreateVersion7(), a, b, i.Mensagem);
            }));
            banco.Dependencias.AddRange(dependencias.Select(d => new Dependencia(d.OpcaoId, d.RequerOpcaoId)));
            modelo.CombinacoesMudaram(relogio.GetUtcNow());
            await banco.SaveChangesAsync(ct);
            await transacao.CommitAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Respostas.VersaoAntiga();
        }
        return Results.Ok(await ModeloEstrutura.CarregarAsync(banco, modelo, false, ct));
    }
}
