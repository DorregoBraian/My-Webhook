using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using My_Webhook.DTOs;
using My_Webhook.IServices;

namespace My_Webhook.Services
{
    // Busca ofertas en la API pública de Get on Board. No requiere clave.
    // Documentación: https://www.getonbrd.com/doc/openapi.yaml (endpoint /api/v0/search/jobs)
    public class GetOnBoardFuente(
        HttpClient http,
        IOptions<GetOnBoardOptions> options,
        ILogger<GetOnBoardFuente> logger) : IFuenteOfertas
    {
        private const string Plataforma = "GetOnBoard";
        private const int MaxDescripcion = 20000;

        private static readonly Regex RegexEtiquetas = new("<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex RegexEspacios = new(@"\s+", RegexOptions.Compiled);

        public async Task<IReadOnlyList<OfertaEncontrada>> ObtenerOfertasAsync(CancellationToken ct)
        {
            var opt = options.Value;
            if (!opt.Habilitado)
                return [];

            // Tablas de nombres: la API devuelve solo ids para modalidad, seniority y ciudades
            var modalidades = await CargarNombresAsync("modalities", ct);
            var seniorities = await CargarNombresAsync("seniorities", ct);
            var ciudades = await CargarCiudadesAsync(ct);

            var ofertas = new Dictionary<string, OfertaEncontrada>(StringComparer.OrdinalIgnoreCase);

            foreach (var busqueda in opt.Busquedas)
            {
                for (var pagina = 1; pagina <= Math.Max(1, opt.MaxPaginas); pagina++)
                {
                    ct.ThrowIfCancellationRequested();

                    var url = ConstruirUrl(opt, busqueda, pagina);
                    var respuesta = await http.GetFromJsonAsync<RespuestaBusqueda>(url, ct);
                    if (respuesta?.Data is null)
                        break;

                    foreach (var item in respuesta.Data)
                    {
                        var a = item.Attributes;
                        var enlace = item.Links?.PublicUrl;
                        if (a is null || string.IsNullOrWhiteSpace(enlace) || ofertas.ContainsKey(enlace))
                            continue;

                        ofertas[enlace] = new OfertaEncontrada(
                            Url: enlace,
                            Plataforma: Plataforma,
                            Asunto: a.Title ?? "(sin título)",
                            Fecha: a.PublishedAt is long ts
                                ? DateTimeOffset.FromUnixTimeSeconds(ts)
                                : DateTimeOffset.Now,
                            Titulo: a.Title,
                            Descripcion: LimpiarHtml(a.Description),
                            Pais: a.Countries is null ? null : string.Join(", ", a.Countries),
                            Ciudades: NombresDe(a.LocationCities, ciudades),
                            Modalidad: NombreDe(a.Modality, modalidades),
                            Seniority: NombreDe(a.Seniority, seniorities),
                            Categoria: busqueda.Categoria,
                            IdExterno: item.Id,
                            ModalidadRemota: a.RemoteModality);
                    }

                    // Sin más páginas, o ya llegamos al límite configurado
                    if (respuesta.Meta is null || pagina >= respuesta.Meta.TotalPages)
                        break;
                }
            }

            logger.LogInformation("Get on Board: {Cantidad} ofertas en total", ofertas.Count);
            return ofertas.Values.ToList();
        }

        // Arma la URL relativa de búsqueda: search/jobs?query=...&remote=true&lang=es...
        private static string ConstruirUrl(GetOnBoardOptions opt, BusquedaGetOnBoard busqueda, int pagina)
        {
            var parametros = new List<string>
            {
                $"query={Uri.EscapeDataString(busqueda.Palabra)}",
                $"lang={Uri.EscapeDataString(opt.Idioma)}",
                $"per_page={opt.PorPagina}",
                $"page={pagina}",
            };

            if (busqueda.Remoto)
                parametros.Add("remote=true");
            else if (!string.IsNullOrWhiteSpace(busqueda.Pais))
                parametros.Add($"country_code={Uri.EscapeDataString(busqueda.Pais)}");

            return "search/jobs?" + string.Join("&", parametros);
        }

        // Lee un catálogo simple (modalities, seniorities) y devuelve id -> nombre
        private async Task<Dictionary<string, string>> CargarNombresAsync(string recurso, CancellationToken ct)
        {
            var respuesta = await http.GetFromJsonAsync<RespuestaCatalogo>($"{recurso}?per_page=120", ct);
            var nombres = new Dictionary<string, string>();
            foreach (var elemento in respuesta?.Data ?? [])
            {
                if (elemento.Attributes?.Name is { } nombre)
                    nombres[IdComoTexto(elemento.Id)] = nombre;
            }
            return nombres;
        }

        // Recorre todas las páginas de ciudades. Devuelve id -> "Ciudad (País)"
        private async Task<Dictionary<string, string>> CargarCiudadesAsync(CancellationToken ct)
        {
            var nombres = new Dictionary<string, string>();
            var pagina = 1;
            int totalPaginas;
            do
            {
                var respuesta = await http.GetFromJsonAsync<RespuestaCatalogo>(
                    $"cities?per_page=120&page={pagina}", ct);
                foreach (var ciudad in respuesta?.Data ?? [])
                {
                    if (ciudad.Attributes?.Name is not { } nombre)
                        continue;
                    var pais = ciudad.Attributes.Country;
                    nombres[IdComoTexto(ciudad.Id)] = pais is null ? nombre : $"{nombre} ({pais})";
                }
                totalPaginas = respuesta?.Meta?.TotalPages ?? 1;
                pagina++;
            } while (pagina <= totalPaginas);

            return nombres;
        }

        private static string? NombreDe(Relacion? relacion, Dictionary<string, string> nombres) =>
            relacion?.Data is { } referencia && nombres.TryGetValue(IdComoTexto(referencia.Id), out var nombre)
                ? nombre
                : null;

        private static string? NombresDe(RelacionLista? relacion, Dictionary<string, string> nombres)
        {
            if (relacion?.Data is null)
                return null;

            var lista = relacion.Data
                .Select(r => nombres.TryGetValue(IdComoTexto(r.Id), out var n) ? n : null)
                .OfType<string>()
                .ToList();

            return lista.Count == 0 ? null : string.Join(", ", lista);
        }

        // Quita etiquetas HTML y espacios de la descripción
        private static string? LimpiarHtml(string? html)
        {
            if (string.IsNullOrWhiteSpace(html))
                return null;

            var texto = WebUtility.HtmlDecode(RegexEtiquetas.Replace(html, " "));
            texto = RegexEspacios.Replace(texto, " ").Trim();
            return texto.Length > MaxDescripcion ? texto[..MaxDescripcion] : texto;
        }

        // Los ids llegan como número o como texto según el endpoint
        private static string IdComoTexto(JsonElement id) =>
            id.ValueKind == JsonValueKind.String ? id.GetString() ?? "" : id.GetRawText();

        // ---- Modelos de la respuesta JSON ----

        private class RespuestaBusqueda
        {
            [JsonPropertyName("data")] public List<ItemTrabajo>? Data { get; set; }
            [JsonPropertyName("meta")] public Paginacion? Meta { get; set; }
        }

        private class RespuestaCatalogo
        {
            [JsonPropertyName("data")] public List<ElementoCatalogo>? Data { get; set; }
            [JsonPropertyName("meta")] public Paginacion? Meta { get; set; }
        }

        private class Paginacion
        {
            [JsonPropertyName("total_pages")] public int TotalPages { get; set; }
        }

        private class ItemTrabajo
        {
            [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
            [JsonPropertyName("attributes")] public AtributosTrabajo? Attributes { get; set; }
            [JsonPropertyName("links")] public EnlacesTrabajo? Links { get; set; }
        }

        private class AtributosTrabajo
        {
            [JsonPropertyName("title")] public string? Title { get; set; }
            [JsonPropertyName("description")] public string? Description { get; set; }
            [JsonPropertyName("countries")] public List<string>? Countries { get; set; }
            [JsonPropertyName("remote_modality")] public string? RemoteModality { get; set; }
            [JsonPropertyName("published_at")] public long? PublishedAt { get; set; }
            [JsonPropertyName("location_cities")] public RelacionLista? LocationCities { get; set; }
            [JsonPropertyName("modality")] public Relacion? Modality { get; set; }
            [JsonPropertyName("seniority")] public Relacion? Seniority { get; set; }
        }

        private class EnlacesTrabajo
        {
            [JsonPropertyName("public_url")] public string? PublicUrl { get; set; }
        }

        private class Relacion
        {
            [JsonPropertyName("data")] public Referencia? Data { get; set; }
        }

        private class RelacionLista
        {
            [JsonPropertyName("data")] public List<Referencia>? Data { get; set; }
        }

        private class Referencia
        {
            [JsonPropertyName("id")] public JsonElement Id { get; set; }
        }

        private class ElementoCatalogo
        {
            [JsonPropertyName("id")] public JsonElement Id { get; set; }
            [JsonPropertyName("attributes")] public AtributosCatalogo? Attributes { get; set; }
        }

        private class AtributosCatalogo
        {
            [JsonPropertyName("name")] public string? Name { get; set; }
            [JsonPropertyName("country")] public string? Country { get; set; }
        }
    }
}
