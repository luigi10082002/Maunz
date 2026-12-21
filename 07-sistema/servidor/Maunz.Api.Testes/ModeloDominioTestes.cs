using Maunz.Api.Modulos.Cadastros.Dominio;

namespace Maunz.Api.Testes;

public sealed class ModeloDominioTestes
{
    private static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid(), D = Guid.NewGuid();
    private static readonly HashSet<Guid> Todas = [A, B, C];

    private static IReadOnlyList<ErroCampo> Dep(params (Guid de, Guid para)[] l) =>
        CombinacoesModelo.Validar(Todas, [], l.Select(x => new DependenciaProposta(x.de, x.para)).ToList());

    [Fact]
    public void Ordenar_segue_a_ordem_dos_bytes_do_uuid()
    {
        var menor = Guid.Parse("00000000-0000-0000-0000-000000000001");
        var maior = Guid.Parse("01000000-0000-0000-0000-000000000000");
        Assert.Equal((menor, maior), CombinacoesModelo.Ordenar(maior, menor));
        Assert.Equal((menor, maior), CombinacoesModelo.Ordenar(menor, maior));
    }

    [Fact]
    public void Par_repetido_inclusive_invertido_opcao_de_fora_e_par_com_ela_mesma_dao_erro()
    {
        var erros = CombinacoesModelo.Validar(Todas,
            [new(A, B, "x"), new(B, A, "x"), new(A, D, "x"), new(C, C, "x")], []);

        Assert.Equal(["incompatibilidades[1]", "incompatibilidades[2].opcaoBId", "incompatibilidades[3].opcaoBId"], erros.Select(e => e.Campo));
        Assert.Empty(CombinacoesModelo.Validar(Todas, [new(A, B, "x"), new(A, C, "x")], []));
    }

    [Fact]
    public void Dependencia_circular_direta_ou_por_cadeia_da_erro_e_cadeia_sem_volta_passa()
    {
        Assert.Empty(Dep((A, B), (B, C), (A, C)));
        Assert.Equal(["dependencias[1]"], Dep((A, B), (B, A)).Select(e => e.Campo));
        Assert.Equal(["dependencias[2]"], Dep((A, B), (B, C), (C, A)).Select(e => e.Campo));
        Assert.Equal(["dependencias[0].requerOpcaoId"], Dep((A, A)).Select(e => e.Campo));
        Assert.Equal(["dependencias[1]"], Dep((A, B), (A, B)).Select(e => e.Campo));
    }

    [Fact]
    public void Publicacao_lista_tudo_o_que_falta()
    {
        Assert.Single(PublicacaoModelo.Faltas([]));

        var faltas = PublicacaoModelo.Faltas([
            new("Cor", PermissaoParte.Lista, 0, false, null),
            new("Estampa", PermissaoParte.Lista, 2, false, null),
            new("Textos", PermissaoParte.Livre, 0, false, null),
            new("Nome", PermissaoParte.Fixa, 0, false, new(TipoArea.Texto, 0)),
        ]);

        Assert.Equal(4, faltas.Count);
        Assert.Empty(PublicacaoModelo.Faltas([
            new("Cor", PermissaoParte.Lista, 2, true, null),
            new("Textos", PermissaoParte.Livre, 0, false, new(TipoArea.Texto, 1)),
            new("Fotos", PermissaoParte.Livre, 0, false, new(TipoArea.Imagem, 0)),
        ]));
    }
}
