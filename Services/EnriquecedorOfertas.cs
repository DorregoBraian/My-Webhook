using Microsoft.Extensions.Options;
using My_Webhook.DTOs;
using My_Webhook.IServices;

namespace My_Webhook.Services
{
    // Completa con los datos de la página las ofertas que llegaron por Gmail.
    // Get on Board ya trae sus datos desde la API, así que no se vuelve a leer.
    public class EnriquecedorOfertas(
        ILectorPaginas lector,
        IOptions<LecturaOptions> opciones,
        ILogger<EnriquecedorOfertas> logger)
    {
        private readonly LecturaOptions _opciones = opciones.Value;

        public async Task<IReadOnlyList<OfertaEncontrada>> EnriquecerAsync(
            IReadOnlyList<OfertaEncontrada> ofertas, CancellationToken ct)
        {
            if (!_opciones.Habilitada)
                return ofertas;

            var resultado = new List<OfertaEncontrada>(ofertas.Count);
            var leidas = 0;

            foreach (var oferta in ofertas)
            {
                if (oferta.Plataforma == "GetOnBoard" || leidas >= _opciones.MaxPaginasPorCiclo)
                {
                    resultado.Add(oferta);
                    continue;
                }

                if (leidas > 0)
                    await Task.Delay(TimeSpan.FromSeconds(_opciones.PausaSegundos), ct);

                leidas++;
                var html = await lector.ObtenerHtmlAsync(oferta.Url, ct);
                if (html is null)
                {
                    resultado.Add(oferta);
                    continue;
                }

                var datos = ExtractorOferta.Extraer(html);
                logger.LogInformation("Página de {Url}: JSON-LD {Json}, ciudad {Ciudad}, modalidad {Modalidad}",
                    oferta.Url, datos.DesdeJsonLd, datos.Ciudades ?? "-", datos.Modalidad ?? "-");

                resultado.Add(oferta with
                {
                    Titulo = datos.Titulo ?? oferta.Titulo,
                    Descripcion = datos.Descripcion ?? oferta.Descripcion,
                    Pais = datos.Pais ?? oferta.Pais,
                    Ciudades = datos.Ciudades ?? oferta.Ciudades,
                    Modalidad = datos.Modalidad ?? oferta.Modalidad,
                    ModalidadRemota = datos.ModalidadRemota ?? oferta.ModalidadRemota,
                    Empresa = datos.Empresa ?? oferta.Empresa,
                });
            }

            return resultado;
        }
    }
}
