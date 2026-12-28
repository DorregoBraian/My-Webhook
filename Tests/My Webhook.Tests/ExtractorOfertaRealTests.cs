using My_Webhook.Services;
using Xunit;
using Xunit.Abstractions;

namespace My_Webhook.Tests
{
    // Prueba manual con una oferta real guardada como .html.
    // Uso (PowerShell):
    //   $env:OFERTA_HTML = "C:\ruta\oferta.html"
    //   dotnet test --filter ExtractorOfertaReal --logger "console;verbosity=detailed"
    // Si OFERTA_HTML no está configurada, la prueba no hace nada.
    public class ExtractorOfertaRealTests(ITestOutputHelper salida)
    {
        [Fact]
        public void ExtractorOfertaReal()
        {
            var ruta = Environment.GetEnvironmentVariable("OFERTA_HTML");
            if (string.IsNullOrWhiteSpace(ruta))
            {
                salida.WriteLine("OFERTA_HTML no está configurada: se omite la prueba real.");
                return;
            }

            Assert.True(File.Exists(ruta), $"No existe el archivo: {ruta}");

            var html = File.ReadAllText(ruta);
            var datos = ExtractorOferta.Extraer(html);

            salida.WriteLine($"Archivo:          {ruta}");
            salida.WriteLine($"Usó JSON-LD:      {datos.DesdeJsonLd}");
            salida.WriteLine($"Título:           {datos.Titulo ?? "(vacío)"}");
            salida.WriteLine($"Empresa:          {datos.Empresa ?? "(vacía)"}");
            salida.WriteLine($"País:             {datos.Pais ?? "(vacío)"}");
            salida.WriteLine($"Ciudades:         {datos.Ciudades ?? "(vacías)"}");
            salida.WriteLine($"Modalidad:        {datos.Modalidad ?? "(vacía)"}");
            salida.WriteLine($"Remota:           {datos.ModalidadRemota ?? "(vacía)"}");
            salida.WriteLine($"Descripción:      {datos.Descripcion?.Length ?? 0} caracteres");
            salida.WriteLine(datos.Descripcion is { Length: > 0 } d ? $"Inicio descripción: {d[..Math.Min(300, d.Length)]}" : "Sin descripción");

            // Si la página no trae nada útil, la prueba falla para que se note
            Assert.True(datos.Titulo is not null || datos.Descripcion is not null,
                "No se encontró ni título ni descripción en la página.");
        }
    }
}
