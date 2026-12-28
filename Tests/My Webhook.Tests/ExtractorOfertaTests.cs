using My_Webhook.Services;
using Xunit;

namespace My_Webhook.Tests
{
    public class ExtractorOfertaTests
    {
        // Página de ejemplo con un JobPosting completo (JSON-LD)
        private const string PaginaCompleta = """
            <html><head>
            <title>Pagina</title>
            <script type="application/ld+json">
            {
              "@context": "https://schema.org",
              "@type": "JobPosting",
              "title": "Desarrollador .NET &amp; Angular",
              "hiringOrganization": { "@type": "Organization", "name": "Acme SA" },
              "description": "<p>Buscamos <b>desarrollador</b> con C# y SQL.</p><ul><li>Remoto</li></ul>",
              "employmentType": "FULL_TIME",
              "jobLocationType": "TELECOMMUTE",
              "jobLocation": {
                "@type": "Place",
                "address": { "@type": "PostalAddress", "addressLocality": "Quilmes", "addressCountry": "AR" }
              }
            }
            </script>
            </head><body></body></html>
            """;

        [Fact]
        public void LeeTodosLosDatosDelJobPosting()
        {
            var datos = ExtractorOferta.Extraer(PaginaCompleta);

            Assert.True(datos.DesdeJsonLd);
            Assert.Equal("Desarrollador .NET & Angular", datos.Titulo);
            Assert.Equal("Acme SA", datos.Empresa);
            Assert.Equal("Buscamos desarrollador con C# y SQL. Remoto", datos.Descripcion);
            Assert.Equal("AR", datos.Pais);
            Assert.Equal("Quilmes (AR)", datos.Ciudades);
            Assert.Equal("Full time", datos.Modalidad);
            Assert.Equal("fully_remote", datos.ModalidadRemota);
        }

        [Fact]
        public void EncuentraJobPostingDentroDeGraph()
        {
            const string html = """
                <script type="application/ld+json">
                { "@context": "https://schema.org", "@graph": [
                    { "@type": "WebSite", "name": "Sitio" },
                    { "@type": ["Thing", "JobPosting"], "title": "QA Junior", "employmentType": ["PART_TIME"] }
                ] }
                </script>
                """;

            var datos = ExtractorOferta.Extraer(html);

            Assert.True(datos.DesdeJsonLd);
            Assert.Equal("QA Junior", datos.Titulo);
            Assert.Equal("Part time", datos.Modalidad);
            Assert.Null(datos.ModalidadRemota);
        }

        [Fact]
        public void TomaLaPrimeraUbicacionCuandoHayVarias()
        {
            const string html = """
                <script type="application/ld+json">
                { "@type": "JobPosting", "title": "Dev", "jobLocation": [
                    { "address": { "addressLocality": "Mar del Plata", "addressCountry": { "name": "AR" } } },
                    { "address": { "addressLocality": "Córdoba", "addressCountry": "AR" } }
                ] }
                </script>
                """;

            var datos = ExtractorOferta.Extraer(html);

            Assert.Equal("Mar del Plata (AR)", datos.Ciudades);
            Assert.Equal("AR", datos.Pais);
        }

        [Fact]
        public void IgnoraJsonMalFormadoYUsaLasEtiquetasMeta()
        {
            const string html = """
                <script type="application/ld+json">{ esto no es json }</script>
                <meta property="og:title" content="Analista de datos &amp; BI">
                <meta property="og:description" content="<p>Trabajo híbrido</p>">
                """;

            var datos = ExtractorOferta.Extraer(html);

            Assert.False(datos.DesdeJsonLd);
            Assert.Equal("Analista de datos & BI", datos.Titulo);
            Assert.Equal("Trabajo híbrido", datos.Descripcion);
            Assert.Null(datos.Ciudades);
        }

        [Fact]
        public void PaginaSinDatosDevuelveTodoVacio()
        {
            var datos = ExtractorOferta.Extraer("<html><body>Iniciá sesión para ver la oferta</body></html>");

            Assert.False(datos.DesdeJsonLd);
            Assert.Null(datos.Titulo);
            Assert.Null(datos.Descripcion);
            Assert.Null(datos.Ciudades);
        }

        [Fact]
        public void HtmlVacioNoRompe()
        {
            var datos = ExtractorOferta.Extraer("   ");

            Assert.Equal(DatosOferta.Vacio, datos);
        }
    }
}
