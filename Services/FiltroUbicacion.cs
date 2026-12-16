using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using My_Webhook.DTOs;
using My_Webhook.IServices;
using static My_Webhook.IServices.EstadoUbicacion;

namespace My_Webhook.Services
{
    // Reglas de ubicación y modalidad:
    // - Remoto: se acepta. En inglés solo desde países hispanohablantes.
    // - Presencial o híbrido en Buenos Aires a 35 km o menos: se acepta.
    // - Híbrido en Buenos Aires a más de 35 km: se acepta.
    // - Presencial en Buenos Aires a más de 35 km: se descarta.
    // - Presencial o híbrido en otra provincia o en el exterior: se descarta.
    // - Sin datos suficientes: revisar.
    public class FiltroUbicacion(UbicacionOptions opciones, IReadOnlyList<Localidad> localidades) : IFiltroUbicacion
    {
        private enum Modalidad { Remota, Hibrida, Presencial }

        private static readonly HashSet<string> ProvinciasBuenosAires =
        [
            "buenos aires",
            "ciudad autonoma de buenos aires",
        ];

        // Nombre de país (sin acentos, minúsculas) -> código ISO
        private static readonly Dictionary<string, string> CodigosDePais = new()
        {
            ["argentina"] = "AR", ["mexico"] = "MX", ["chile"] = "CL", ["colombia"] = "CO",
            ["uruguay"] = "UY", ["peru"] = "PE", ["espana"] = "ES", ["ecuador"] = "EC",
            ["venezuela"] = "VE", ["bolivia"] = "BO", ["paraguay"] = "PY", ["costa rica"] = "CR",
            ["panama"] = "PA", ["republica dominicana"] = "DO", ["guatemala"] = "GT",
            ["honduras"] = "HN", ["nicaragua"] = "NI", ["el salvador"] = "SV",
            ["puerto rico"] = "PR", ["cuba"] = "CU",
        };

        private static readonly string[] PalabrasInglesas =
            [" the ", " and ", " you ", " with ", " our ", " team ", " will ", " are "];
        private static readonly string[] PalabrasEspanolas =
            [" de ", " la ", " el ", " y ", " con ", " para ", " los ", " las ", " una "];

        private static readonly Regex RegexCiudadConPais = new(@"^(?<nombre>.+?)\s*\((?<pais>[^)]+)\)$");

        public static IReadOnlyList<Localidad> CargarLocalidades(string ruta)
        {
            if (!File.Exists(ruta))
                throw new FileNotFoundException("No se encontró el archivo de localidades.", ruta);

            var json = File.ReadAllText(ruta);
            return JsonSerializer.Deserialize<List<Localidad>>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            }) ?? [];
        }

        public ResultadoUbicacion Evaluar(OfertaEncontrada oferta)
        {
            var modalidad = ClasificarModalidad(oferta.ModalidadRemota);
            if (modalidad is null)
                return new(Revisar, "Sin datos de modalidad (la oferta llegó por correo)");

            return modalidad == Modalidad.Remota
                ? EvaluarRemota(oferta)
                : EvaluarPresencial(oferta, modalidad.Value);
        }

        private static Modalidad? ClasificarModalidad(string? valor)
        {
            switch (valor)
            {
                case "fully_remote":
                case "remote_local":
                case "temporarily_remote":
                    return Modalidad.Remota;
                case "hybrid":
                    return Modalidad.Hibrida;
                case "no_remote":
                    return Modalidad.Presencial;
                default:
                    return null;
            }
        }

        private ResultadoUbicacion EvaluarRemota(OfertaEncontrada oferta)
        {
            if (DetectarIdioma(oferta.Descripcion ?? oferta.Titulo) != "en")
                return new(Aceptada, "Remota, en español");

            var paises = PaisesDe(oferta.Pais);
            if (paises.Count == 0)
                return new(Revisar, "Remota en inglés, sin país indicado");

            if (paises.Any(EsHispanohablante))
                return new(Aceptada, "Remota en inglés desde un país hispanohablante");

            return new(Descartada, $"Remota en inglés desde {string.Join(", ", paises)} (no hispanohablante)");
        }

        private ResultadoUbicacion EvaluarPresencial(OfertaEncontrada oferta, Modalidad modalidad)
        {
            var ciudades = ParsearCiudades(oferta.Ciudades);
            if (ciudades.Count == 0)
            {
                var paises = PaisesDe(oferta.Pais);
                if (paises.Count == 0)
                    return new(Revisar, "Presencial sin ciudad ni país");
                if (paises.Any(p => CodigoDe(p) == "AR"))
                    return new(Revisar, "Presencial en Argentina, sin ciudad indicada");
                return new(Descartada, $"Presencial o híbrida en {string.Join(", ", paises)}");
            }

            foreach (var (nombre, pais) in ciudades)
            {
                var localidad = BuscarLocalidad(nombre, pais);
                if (localidad is not null)
                    return EvaluarLocalidad(localidad, modalidad);
            }

            var primera = ciudades[0];
            if (primera.Pais is null || CodigoDe(primera.Pais) == "AR")
                return new(Revisar, $"Ciudad no reconocida: {primera.Nombre}");

            return new(Descartada, $"Presencial o híbrida en {primera.Pais}");
        }

        private ResultadoUbicacion EvaluarLocalidad(Localidad localidad, Modalidad modalidad)
        {
            var distancia = DistanciaKm(opciones.Latitud, opciones.Longitud, localidad.Latitud, localidad.Longitud);
            var km = distancia.ToString("0", CultureInfo.InvariantCulture);

            if (!ProvinciasBuenosAires.Contains(Normalizar(localidad.Provincia)))
                return new(Descartada, $"{localidad.Nombre} ({localidad.Provincia}): fuera de Buenos Aires, solo remoto");

            if (distancia <= opciones.RadioKmPresencialOHibrido)
                return new(Aceptada, $"{localidad.Nombre}, a {km} km ({modalidad})");

            if (modalidad == Modalidad.Hibrida)
                return new(Aceptada, $"Híbrida en {localidad.Nombre}, a {km} km (más de {opciones.RadioKmPresencialOHibrido} km)");

            return new(Descartada, $"Presencial en {localidad.Nombre}, a {km} km (más de {opciones.RadioKmPresencialOHibrido} km)");
        }

        private Localidad? BuscarLocalidad(string nombre, string? pais)
        {
            var codigo = pais is null ? null : CodigoDe(pais);
            var buscado = Normalizar(nombre);

            return localidades.FirstOrDefault(l =>
                (codigo is null || l.Pais == codigo) &&
                (Normalizar(l.Nombre) == buscado ||
                 (l.Alias is not null && l.Alias.Any(a => Normalizar(a) == buscado))));
        }

        // "Buenos Aires (Argentina), Quilmes (Argentina)" -> [("Buenos Aires", "Argentina"), ...]
        private static List<(string Nombre, string? Pais)> ParsearCiudades(string? texto)
        {
            var resultado = new List<(string Nombre, string? Pais)>();
            if (string.IsNullOrWhiteSpace(texto))
                return resultado;

            foreach (var parte in texto.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            {
                var m = RegexCiudadConPais.Match(parte);
                resultado.Add(m.Success
                    ? (m.Groups["nombre"].Value.Trim(), m.Groups["pais"].Value.Trim())
                    : (parte, null));
            }
            return resultado;
        }

        // "Remoto, Argentina" -> ["Argentina"]. "Remoto" se ignora.
        private static List<string> PaisesDe(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return [];

            return texto.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Where(p => Normalizar(p) != "remoto")
                .ToList();
        }

        private bool EsHispanohablante(string pais)
        {
            var codigo = CodigoDe(pais);
            return codigo is not null && opciones.PaisesHispanohablantes.Contains(codigo);
        }

        private static string? CodigoDe(string pais) =>
            CodigosDePais.TryGetValue(Normalizar(pais), out var codigo) ? codigo : null;

        // Heurística simple: cuenta palabras típicas de cada idioma. Devuelve "en", "es" o null.
        public static string? DetectarIdioma(string? texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return null;

            var t = " " + texto.ToLowerInvariant() + " ";
            var en = PalabrasInglesas.Count(p => t.Contains(p));
            var es = PalabrasEspanolas.Count(p => t.Contains(p));

            if (en >= 3 && en > es) return "en";
            if (es >= 3 && es >= en) return "es";
            return null;
        }

        // Distancia en km entre dos puntos (fórmula de Haversine)
        public static double DistanciaKm(double lat1, double lon1, double lat2, double lon2)
        {
            const double radioTierra = 6371.0;
            var dLat = Grados(lat2 - lat1);
            var dLon = Grados(lon2 - lon1);
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                    Math.Cos(Grados(lat1)) * Math.Cos(Grados(lat2)) *
                    Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 2 * radioTierra * Math.Asin(Math.Sqrt(a));
        }

        private static double Grados(double g) => g * Math.PI / 180.0;

        // Minúsculas, sin acentos y con espacios simples
        public static string Normalizar(string texto)
        {
            var descompuesto = texto.Normalize(NormalizationForm.FormD);
            var sinAcentos = new StringBuilder();
            foreach (var c in descompuesto)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sinAcentos.Append(c);
            }
            return Regex.Replace(sinAcentos.ToString().ToLowerInvariant(), @"\s+", " ").Trim();
        }
    }
}
