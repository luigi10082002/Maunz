using Maunz.Api.Infra;
using Maunz.Api.Modulos.Producao.Entrega;
using QuestPDF.Infrastructure;

namespace Maunz.Api.Modulos.Producao;

public static class ProducaoModulo
{
    public static IServiceCollection AddProducao(this IServiceCollection servicos)
    {
        // Licença Community, com limite de faturamento: confirmar os termos antes de distribuir o ERP (S9, questão 5).
        QuestPDF.Settings.License = LicenseType.Community;
        // Só as fontes que vêm com o pacote (Lato): a ficha sai igual em qualquer máquina e no contêiner.
        QuestPDF.Settings.UseSystemFonts = false;
        // Um emoji no texto do cliente sai como quadrado em vez de impedir a ficha.
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
        return servicos.AddSingleton<IRotas, ProducaoRotas>();
    }
}
