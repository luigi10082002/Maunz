using FluentValidation;
using Maunz.Api.Infra;
using Maunz.Api.Modulos.Usuarios.Aplicacao;
using Maunz.Api.Modulos.Usuarios.Entrega;

namespace Maunz.Api.Modulos.Usuarios;

public static class UsuariosModulo
{
    public static IServiceCollection AddUsuarios(this IServiceCollection servicos) =>
        servicos
            .AddScoped<ProvisionadorDeUsuario>()
            .AddSingleton<IRotas, EuRotas>()
            .AddSingleton<IRotas, AdminRotas>()
            .AddSingleton<IValidator<PapelariaEntrada>, PapelariaValidador>()
            .AddSingleton<IRotas, PapelariaRotas>()
            .AddSingleton<IRotas, TemaRotas>();
}
