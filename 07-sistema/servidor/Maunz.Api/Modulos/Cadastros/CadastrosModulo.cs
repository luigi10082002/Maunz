using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Modulos.Cadastros.Aplicacao;
using Maunz.Api.Modulos.Cadastros.Entrega;

namespace Maunz.Api.Modulos.Cadastros;

public static class CadastrosModulo
{
    public static IServiceCollection AddCadastros(this IServiceCollection servicos) =>
        servicos
            .AddScoped<ContaDoCliente>()
            .AddSingleton<IValidator<ClienteEntrada>, ClienteValidador>()
            .AddSingleton<IValidator<FornecedorEntrada>, FornecedorValidador>()
            .AddSingleton<IValidator<InsumoEntrada>, InsumoValidador>()
            .AddSingleton<IValidator<InsumoFornecedoresEntrada>, InsumoFornecedoresValidador>()
            .AddSingleton<IValidator<ModeloEntrada>, ModeloValidador>()
            .AddSingleton<IValidator<PartesEntrada>, PartesValidador>()
            .AddSingleton<IValidator<CombinacoesEntrada>, CombinacoesValidador>()
            .AddSingleton<IValidator<FichaEntrada>, FichaValidador>()
            .AddSingleton<IRotas, ClienteRotas>()
            .AddSingleton<IRotas, FornecedorRotas>()
            .AddSingleton<IRotas, InsumoRotas>()
            .AddSingleton<IRotas, ModeloRotas>()
            .AddSingleton<IRotas, FichaRotas>()
            .AddSingleton<IRotas, ApoioRotas>()
            .AddSingleton<IValidator<PapelEntrada>, PapelValidador>()
            .AddSingleton<IRotas, PapelRotas>();
}
