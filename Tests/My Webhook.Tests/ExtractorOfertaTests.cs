using My_Webhook.Services;

namespace My_Webhook.Tests;

public class ExtractorOfertaTests
{
    [Fact]
    public void Extraer_JobPostingCompleto_DevuelveTodosLosDatos()
    {
        // Arrange
        const string html = """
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

        // Act
        var resultado = ExtractorOferta.Extraer(html);

        // Assert
        Assert.True(resultado.DesdeJsonLd);
        Assert.Equal("Desarrollador .NET & Angular", resultado.Titulo);
        Assert.Equal("Acme SA", resultado.Empresa);
        Assert.Equal("Buscamos desarrollador con C# y SQL. Remoto", resultado.Descripcion);
        Assert.Equal("AR", resultado.Pais);
        Assert.Equal("Quilmes (AR)", resultado.Ciudades);
        Assert.Equal("Full time", resultado.Modalidad);
        Assert.Equal("fully_remote", resultado.ModalidadRemota);
    }

    [Fact]
    public void Extraer_JobPostingDentroDeGraph_EncuentraLaOferta()
    {
        // Arrange
        const string html = """
            <script type="application/ld+json">
            { "@context": "https://schema.org", "@graph": [
                { "@type": "WebSite", "name": "Sitio" },
                { "@type": ["Thing", "JobPosting"], "title": "QA Junior", "employmentType": ["PART_TIME"] }
            ] }
            </script>
            """;

        // Act
        var resultado = ExtractorOferta.Extraer(html);

        // Assert
        Assert.True(resultado.DesdeJsonLd);
        Assert.Equal("QA Junior", resultado.Titulo);
        Assert.Equal("Part time", resultado.Modalidad);
        Assert.Null(resultado.ModalidadRemota);
    }

    [Fact]
    public void Extraer_MultiplesUbicaciones_DevuelveLaPrimera()
    {
        // Arrange
        const string html = """
            <script type="application/ld+json">
            { "@type": "JobPosting", "title": "Dev", "jobLocation": [
                { "address": { "addressLocality": "Mar del Plata", "addressCountry": { "name": "AR" } } },
                { "address": { "addressLocality": "Córdoba", "addressCountry": "AR" } }
            ] }
            </script>
            """;

        // Act
        var resultado = ExtractorOferta.Extraer(html);

        // Assert
        Assert.Equal("Mar del Plata (AR)", resultado.Ciudades);
        Assert.Equal("AR", resultado.Pais);
    }

    [Fact]
    public void Extraer_JsonMalFormado_UsaLasEtiquetasMeta()
    {
        // Arrange
        const string html = """
            <script type="application/ld+json">{ esto no es json }</script>
            <meta property="og:title" content="Analista de datos &amp; BI">
            <meta property="og:description" content="<p>Trabajo híbrido</p>">
            """;

        // Act
        var resultado = ExtractorOferta.Extraer(html);

        // Assert
        Assert.False(resultado.DesdeJsonLd);
        Assert.Equal("Analista de datos & BI", resultado.Titulo);
        Assert.Equal("Trabajo híbrido", resultado.Descripcion);
        Assert.Null(resultado.Ciudades);
    }

    [Fact]
    public void Extraer_PaginaSinDatos_DevuelveTodoVacio()
    {
        // Arrange
        const string html = "<html><body>Iniciá sesión para ver la oferta</body></html>";

        // Act
        var resultado = ExtractorOferta.Extraer(html);

        // Assert
        Assert.False(resultado.DesdeJsonLd);
        Assert.Null(resultado.Titulo);
        Assert.Null(resultado.Descripcion);
        Assert.Null(resultado.Ciudades);
    }

    [Fact]
    public void Extraer_HtmlVacio_DevuelveDatosVacios()
    {
        // Arrange
        const string html = "   ";

        // Act
        var resultado = ExtractorOferta.Extraer(html);

        // Assert
        Assert.Equal(DatosOferta.Vacio, resultado);
    }
}
