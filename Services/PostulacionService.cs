using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using My_Webhook.Data;
using My_Webhook.DTOs;

namespace My_Webhook.Services
{
    // Prepara la postulación abriendo la oferta con Playwright y guardando una captura.
    // NUNCA hace clic en "Postularme" ni envía formularios: la postulación la hacés vos.
    public class PostulacionService(
        IOptions<PostulacionOptions> opciones,
        IHostEnvironment entorno,
        ILogger<PostulacionService> logger)
    {
        private readonly PostulacionOptions _opciones = opciones.Value;

        public async Task<ResultadoPostulacion> PrepararAsync(OfertaRegistro oferta, CancellationToken ct)
        {
            var carpeta = Path.Combine(entorno.ContentRootPath, _opciones.CarpetaCapturas);
            Directory.CreateDirectory(carpeta);
            var ruta = Path.Combine(carpeta, $"oferta-{oferta.Id}.png");

            using var playwright = await Playwright.CreateAsync();
            await using var navegador = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = _opciones.Headless,
            });

            var pagina = await navegador.NewPageAsync();
            var timeout = _opciones.TimeoutSegundos * 1000;

            logger.LogInformation("Abriendo la oferta {Id} para preparar la postulación", oferta.Id);
            await pagina.GotoAsync(oferta.Url, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = timeout,
            });

            // Pequeña espera para que termine de dibujarse el contenido de la oferta
            await pagina.WaitForTimeoutAsync(2000);

            var titulo = await pagina.TitleAsync();
            await pagina.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = ruta,
                FullPage = true,
            });

            // Solo miramos si hay un botón de postulación; no se toca
            var botones = pagina.Locator("a, button").Filter(new LocatorFilterOptions
            {
                HasTextRegex = new Regex("postul|aplicar|apply", RegexOptions.IgnoreCase),
            });
            var botonEncontrado = await botones.CountAsync() > 0;

            logger.LogInformation("Captura de la oferta {Id} guardada en {Ruta} (botón de postulación: {Boton})",
                oferta.Id, ruta, botonEncontrado);

            return new ResultadoPostulacion(ruta, titulo, botonEncontrado);
        }
    }

    public record ResultadoPostulacion(string RutaCaptura, string Titulo, bool BotonEncontrado);
}
