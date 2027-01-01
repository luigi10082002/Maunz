using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Maunz.Api.Infra.Banco.Migracoes
{
    /// <summary>
    /// As fontes dos textos da capa que vêm com o sistema (as do protótipo; arquivos em web/public/fontes/capa). Só dados:
    /// o modelo não muda, por isso não há arquivo Designer.
    /// </summary>
    [DbContext(typeof(MaunzDbContext))]
    [Migration("20261231235000_FontesDaCapa")]
    public partial class FontesDaCapa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
            INSERT INTO fonte (nome, arquivo, licenca) VALUES
              ('Manuscrita', 'pacifico-latin-400-normal.woff2', 'OFL 1.1'),
              ('Clássica', 'playfair-display-latin-600-normal.woff2', 'OFL 1.1'),
              ('Divertida', 'baloo-2-latin-600-normal.woff2', 'OFL 1.1'),
              ('Moderna', 'montserrat-latin-600-normal.woff2', 'OFL 1.1'),
              ('Título', 'bebas-neue-latin-400-normal.woff2', 'OFL 1.1'),
              ('Delicada', 'dancing-script-latin-600-normal.woff2', 'OFL 1.1'),
              ('Convite', 'great-vibes-latin-400-normal.woff2', 'OFL 1.1'),
              ('À mão', 'caveat-latin-600-normal.woff2', 'OFL 1.1'),
              ('Máquina', 'special-elite-latin-400-normal.woff2', 'Apache 2.0')
            ON CONFLICT DO NOTHING;
            """);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql(
            "DELETE FROM fonte f WHERE f.arquivo LIKE '%-latin-%-normal.woff2' AND NOT EXISTS (SELECT 1 FROM area_fonte a WHERE a.fonte_id = f.id);");
    }
}
