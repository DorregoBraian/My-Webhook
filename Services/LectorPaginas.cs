using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using My_Webhook.DTOs;
using My_Webhook.IServices;

namespace My_Webhook.Services
{
    // Abre cada página de oferta con Playwright y devuelve su HTML ya renderizado.
    // Solo lee: no hace clic ni completa formularios.
    public class LectorPaginas(IOptions<LecturaOptions> opciones, ILogger<LectorPaginas> logger) : ILectorPaginas
    {
        private readonly LecturaOptions _opciones = opciones.Value;

        public async Task<string?> ObtenerHtmlAsync(string url, CancellationToken ct)
        {
            try
            {
                using var playwright = await Playwright.CreateAsync();
                await using var navegador = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
                {
                    Headless = _opciones.Headless,
                });

                var pagina = await navegador.NewPageAsync();
                await pagina.GotoAsync(url, new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = _opciones.TimeoutSegundos * 1000,
                });

                // Pequeña espera para que termine de dibujarse el contenido
                await pagina.WaitForTimeoutAsync(1500);
                return await pagina.ContentAsync();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "No se pudo leer la página {Url}", url);
                return null;
            }
        }
    }
}
