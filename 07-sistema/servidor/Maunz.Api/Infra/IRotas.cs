namespace Maunz.Api.Infra;

/// <summary>Cada módulo registra uma implementação para mapear as suas rotas.</summary>
public interface IRotas
{
    void Mapear(IEndpointRouteBuilder rotas);
}
