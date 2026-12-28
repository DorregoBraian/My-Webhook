using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace My_Webhook.Services
{
    // Saca los datos de una oferta a partir del HTML de su página.
    // Primero busca el bloque JSON-LD "JobPosting" (estándar que usan muchas webs de empleo).
    // Si no existe, usa las etiquetas og:title y og:description como respaldo.
    public static class ExtractorOferta
    {
        private const int MaxDescripcion = 20000;

        private static readonly Regex RegexJsonLd = new(
            @"<script[^>]*type\s*=\s*[""']application/ld\+json[""'][^>]*>(?<json>.*?)</script>",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);

        private static readonly Regex RegexEtiquetas = new("<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex RegexEspacios = new(@"\s+", RegexOptions.Compiled);

        public static DatosOferta Extraer(string html)
        {
            if (string.IsNullOrWhiteSpace(html))
                return DatosOferta.Vacio;

            var posting = BuscarJobPosting(html);
            if (posting is not null)
                return DesdeJobPosting(posting.Value);

            return new DatosOferta(
                Titulo: Meta(html, "og:title") ?? Meta(html, "twitter:title"),
                Empresa: null,
                Descripcion: LimpiarTexto(Meta(html, "og:description")),
                Pais: null,
                Ciudades: null,
                Modalidad: null,
                ModalidadRemota: null,
                DesdeJsonLd: false);
        }

        // ---- JSON-LD ----

        // Recorre todos los bloques JSON-LD de la página y devuelve el primer JobPosting
        private static JsonElement? BuscarJobPosting(string html)
        {
            foreach (Match bloque in RegexJsonLd.Matches(html))
            {
                JsonDocument documento;
                try
                {
                    documento = JsonDocument.Parse(bloque.Groups["json"].Value);
                }
                catch (JsonException)
                {
                    // Muchas páginas tienen JSON-LD mal formado: se ignora ese bloque
                    continue;
                }

                var encontrado = BuscarEnNodo(documento.RootElement);
                if (encontrado is not null)
                    return encontrado.Value.Clone();
            }
            return null;
        }

        // Puede ser un objeto, una lista o un "@graph" con varios objetos
        private static JsonElement? BuscarEnNodo(JsonElement nodo)
        {
            switch (nodo.ValueKind)
            {
                case JsonValueKind.Array:
                    foreach (var hijo in nodo.EnumerateArray())
                    {
                        var r = BuscarEnNodo(hijo);
                        if (r is not null) return r;
                    }
                    return null;

                case JsonValueKind.Object:
                    if (EsJobPosting(nodo))
                        return nodo;
                    if (nodo.TryGetProperty("@graph", out var grafo))
                        return BuscarEnNodo(grafo);
                    return null;

                default:
                    return null;
            }
        }

        private static bool EsJobPosting(JsonElement nodo)
        {
            if (!nodo.TryGetProperty("@type", out var tipo))
                return false;

            return tipo.ValueKind switch
            {
                JsonValueKind.String => tipo.GetString() == "JobPosting",
                JsonValueKind.Array => tipo.EnumerateArray()
                    .Any(t => t.ValueKind == JsonValueKind.String && t.GetString() == "JobPosting"),
                _ => false,
            };
        }

        private static DatosOferta DesdeJobPosting(JsonElement posting)
        {
            var titulo = Texto(posting, "title");
            var empresa = Texto(posting, "hiringOrganization", "name");
            var descripcion = LimpiarTexto(Texto(posting, "description"));

            // jobLocation puede ser un objeto o una lista; tomamos la primera ubicación
            string? ciudad = null, pais = null;
            if (posting.TryGetProperty("jobLocation", out var ubicacion))
            {
                var primera = ubicacion.ValueKind == JsonValueKind.Array
                    ? ubicacion.EnumerateArray().FirstOrDefault()
                    : ubicacion;

                if (primera.ValueKind == JsonValueKind.Object)
                {
                    ciudad = Texto(primera, "address", "addressLocality");
                    pais = Texto(primera, "address", "addressCountry");
                }
            }

            // Ciudades con el formato "Nombre (Pais)" que entiende el filtro de ubicación
            var ciudades = ciudad is null ? null : pais is null ? ciudad : $"{ciudad} ({pais})";

            var modalidad = Mapear(Texto(posting, "employmentType"), ModalidadesEmpleo);

            // TELECOMMUTE = trabajo 100% remoto
            var remota = Texto(posting, "jobLocationType") == "TELECOMMUTE" ? "fully_remote" : null;

            return new DatosOferta(
                Titulo: titulo,
                Empresa: empresa,
                Descripcion: descripcion,
                Pais: pais,
                Ciudades: ciudades,
                Modalidad: modalidad,
                ModalidadRemota: remota,
                DesdeJsonLd: true);
        }

        // Lee un texto anidado: Texto(nodo, "a", "b") = nodo.a.b
        // Si el valor es una lista, toma el primer texto. Acepta objetos con "name".
        private static string? Texto(JsonElement nodo, params string[] ruta)
        {
            var actual = nodo;
            foreach (var clave in ruta)
            {
                if (actual.ValueKind != JsonValueKind.Object || !actual.TryGetProperty(clave, out actual))
                    return null;
            }

            return actual.ValueKind switch
            {
                JsonValueKind.String => Limpio(actual.GetString()),
                JsonValueKind.Array => actual.EnumerateArray()
                    .Select(e => e.ValueKind == JsonValueKind.String ? Limpio(e.GetString()) : null)
                    .FirstOrDefault(e => e is not null),
                JsonValueKind.Object when actual.TryGetProperty("name", out var nombre) =>
                    Limpio(nombre.GetString()),
                _ => null,
            };
        }

        private static readonly Dictionary<string, string> ModalidadesEmpleo = new()
        {
            ["FULL_TIME"] = "Full time",
            ["PART_TIME"] = "Part time",
            ["CONTRACTOR"] = "Freelance",
            ["TEMPORARY"] = "Temporal",
            ["INTERN"] = "Práctica",
        };

        private static string? Mapear(string? valor, Dictionary<string, string> tabla) =>
            valor is not null && tabla.TryGetValue(valor.ToUpperInvariant(), out var r) ? r : null;

        // ---- Respaldo con etiquetas meta ----

        private static string? Meta(string html, string propiedad)
        {
            var patron = $@"<meta[^>]*(?:property|name)\s*=\s*[""']{Regex.Escape(propiedad)}[""'][^>]*content\s*=\s*[""'](?<v>[^""']*)[""']";
            var m = Regex.Match(html, patron, RegexOptions.IgnoreCase);
            return m.Success ? Limpio(WebUtility.HtmlDecode(m.Groups["v"].Value)) : null;
        }

        // ---- Limpieza ----

        private static string? Limpio(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return null;
            return RegexEspacios.Replace(WebUtility.HtmlDecode(texto), " ").Trim();
        }

        private static string? LimpiarTexto(string? html)
        {
            if (string.IsNullOrWhiteSpace(html))
                return null;
            var texto = Limpio(RegexEtiquetas.Replace(html, " "));
            return texto is null ? null : texto.Length > MaxDescripcion ? texto[..MaxDescripcion] : texto;
        }
    }

    public record DatosOferta(
        string? Titulo,
        string? Empresa,
        string? Descripcion,
        string? Pais,
        string? Ciudades,
        string? Modalidad,
        string? ModalidadRemota,
        bool DesdeJsonLd)
    {
        public static readonly DatosOferta Vacio = new(null, null, null, null, null, null, null, false);
    }
}
