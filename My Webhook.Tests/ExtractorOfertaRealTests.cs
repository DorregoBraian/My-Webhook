using My_Webhook.Services;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace My_Webhook.Tests;

public class ExtractorOfertaRealTests(ITestOutputHelper salida)
{
    [Fact]
    public void Extraer_ArchivoHtmlConfigurado_DevuelveDatos()
    {
        // Arrange
        var ruta = Environment.GetEnvironmentVariable("OFERTA_HTML");
        if (string.IsNullOrWhiteSpace(ruta))
            throw SkipException.ForSkip("OFERTA_HTML no está configurada; prueba manual omitida.");

        Assert.True(File.Exists(ruta), $"No existe el archivo: {ruta}");
        var html = File.ReadAllText(ruta);

        // Act
        var datos = ExtractorOferta.Extraer(html);

        // Assert
        salida.WriteLine($"Archivo:          {ruta}");
        salida.WriteLine($"Usó JSON-LD:      {datos.DesdeJsonLd}");
        salida.WriteLine($"Título:           {datos.Titulo ?? "(vacío)"}");
        salida.WriteLine($"Empresa:          {datos.Empresa ?? "(vacía)"}");
        salida.WriteLine($"País:             {datos.Pais ?? "(vacío)"}");
        salida.WriteLine($"Ciudades:         {datos.Ciudades ?? "(vacías)"}");
        salida.WriteLine($"Modalidad:        {datos.Modalidad ?? "(vacía)"}");
        salida.WriteLine($"Remota:           {datos.ModalidadRemota ?? "(vacía)"}");
        salida.WriteLine($"Descripción:      {datos.Descripcion?.Length ?? 0} caracteres");
        salida.WriteLine(
            datos.Descripcion is { Length: > 0 } descripcion
                ? $"Inicio descripción: {descripcion[..Math.Min(300, descripcion.Length)]}"
                : "Sin descripción");

        Assert.True(
            datos.Titulo is not null || datos.Descripcion is not null,
            "No se encontró ni título ni descripción en la página.");
    }
}
