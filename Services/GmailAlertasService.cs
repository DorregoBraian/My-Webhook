using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Gmail.v1;
using Google.Apis.Gmail.v1.Data;
using Google.Apis.Services;
using Google.Apis.Util.Store;
using Microsoft.Extensions.Options;
using My_Webhook.DTOs;
using My_Webhook.IServices;

namespace My_Webhook.Services
{
    // Lee las alertas de empleo de Gmail (solo lectura) y extrae los enlaces de ofertas.
    public class GmailAlertasService(IOptions<GmailOptions> options, IHostEnvironment entorno) : IAlertasGmail
    {
        private static readonly string[] Scopes = [GmailService.Scope.GmailReadonly];

        private static readonly Regex RegexUrl = new(
            @"https?://[^\s""'<>()\[\]]+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Dominio de cada plataforma. Si el enlace contiene el texto, se asigna ese nombre.
        private static readonly (string Pista, string Nombre)[] Plataformas =
        [
            ("linkedin.com", "LinkedIn"),
            ("lnkd.in", "LinkedIn"),
            ("indeed.", "Indeed"),
            ("computrabajo.", "Computrabajo"),
            ("glassdoor.", "Glassdoor"),
        ];

        // Id de oferta de LinkedIn: /jobs/view/4497311336 (también /comm/jobs/view/...)
        private static readonly Regex RegexIdLinkedIn = new(@"/jobs/view/(\d+)", RegexOptions.Compiled);

        // Parámetro jk de Indeed, que identifica cada oferta
        private static readonly Regex RegexJkIndeed = new(@"[?&]jk=([0-9a-f]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        // Imágenes y recursos estáticos que vienen en los correos (banners, logos, etc.)
        private static readonly string[] ExtensionesDeRecurso =
            [".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg", ".css", ".js"];

        // Enlaces que no son ofertas: darse de baja, configuración, login, etc.
        private static readonly string[] Excluir =
            ["unsubscribe", "settings", "preferences", "alert", "login", "signup"];

        public async Task<IReadOnlyList<OfertaEncontrada>> ObtenerOfertasAsync(CancellationToken ct)
        {
            var opt = options.Value;
            using var gmail = await CrearServicioAsync(ct);

            var busqueda = gmail.Users.Messages.List("me");
            busqueda.Q = opt.Consulta;
            busqueda.MaxResults = (uint)Math.Max(1, opt.MaxMensajes);
            var respuesta = await busqueda.ExecuteAsync(ct);

            // Diccionario para no repetir la misma URL dentro de esta ejecución
            var ofertas = new Dictionary<string, OfertaEncontrada>(StringComparer.OrdinalIgnoreCase);

            foreach (var resumen in respuesta.Messages ?? new List<Message>())
            {
                ct.ThrowIfCancellationRequested();

                var mensaje = await gmail.Users.Messages.Get("me", resumen.Id).ExecuteAsync(ct);
                var asunto = mensaje.Payload?.Headers?
                    .FirstOrDefault(h => h.Name == "Subject")?.Value ?? "(sin asunto)";
                var fecha = mensaje.InternalDate is long ms
                    ? DateTimeOffset.FromUnixTimeMilliseconds(ms)
                    : DateTimeOffset.Now;
                var cuerpo = string.Join("\n", TextosDe(mensaje.Payload));

                foreach (var url in ExtraerEnlaces(cuerpo))
                {
                    var plataforma = DetectarPlataforma(url);
                    if (plataforma is null)
                        continue;

                    // Se guarda la URL limpia para que el mismo aviso no aparezca dos veces
                    var limpia = NormalizarUrl(url, plataforma);
                    if (limpia is null)
                        continue;

                    ofertas.TryAdd(limpia, new OfertaEncontrada(limpia, plataforma, asunto, fecha));
                }
            }

            return ofertas.Values.ToList();
        }

        private async Task<GmailService> CrearServicioAsync(CancellationToken ct)
        {
            var opt = options.Value;
            var rutaSecreto = Path.Combine(entorno.ContentRootPath, opt.ClientSecretPath);
            var carpetaToken = Path.Combine(entorno.ContentRootPath, opt.TokenFolder);

            if (!File.Exists(rutaSecreto))
            {
                throw new FileNotFoundException(
                    "No se encontró client_secret.json. Revisa la carpeta secrets.", rutaSecreto);
            }

            Directory.CreateDirectory(carpetaToken);

            // La primera vez abre el navegador para autorizar; después usa el token guardado.
            await using var archivo = File.OpenRead(rutaSecreto);
            var secretos = GoogleClientSecrets.FromStream(archivo).Secrets;

            var credencial = await GoogleWebAuthorizationBroker.AuthorizeAsync(
                secretos,
                Scopes,
                "usuario",
                ct,
                new FileDataStore(carpetaToken, true));

            return new GmailService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credencial,
                ApplicationName = "BuscadorEmpleo"
            });
        }

        // Recorre todas las partes del correo y devuelve el texto (HTML y texto plano).
        private static IEnumerable<string> TextosDe(MessagePart? parte)
        {
            if (parte is null)
                yield break;

            if (parte.Body?.Data is { } datos && parte.MimeType?.StartsWith("text/") == true)
                yield return DecodificarBase64Url(datos);

            foreach (var hijo in parte.Parts ?? new List<MessagePart>())
                foreach (var texto in TextosDe(hijo))
                    yield return texto;
        }

        // Gmail entrega el contenido en base64url, que no es base64 estándar.
        private static string DecodificarBase64Url(string datos)
        {
            var b64 = datos.Replace('-', '+').Replace('_', '/');
            b64 = b64.PadRight(b64.Length + (4 - b64.Length % 4) % 4, '=');
            return Encoding.UTF8.GetString(Convert.FromBase64String(b64));
        }

        private static IEnumerable<string> ExtraerEnlaces(string texto)
        {
            foreach (Match m in RegexUrl.Matches(WebUtility.HtmlDecode(texto)))
                yield return m.Value.TrimEnd('.', ',', ';', ':');
        }

        private static string? DetectarPlataforma(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return null;

            var host = uri.Host.ToLowerInvariant();
            foreach (var (pista, nombre) in Plataformas)
            {
                if (host.Contains(pista))
                    return nombre;
            }
            return null;
        }

        // Devuelve la URL canónica de la oferta, o null si el enlace no es una oferta.
        private static string? NormalizarUrl(string url, string plataforma)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return null;

            var minuscula = url.ToLowerInvariant();
            if (Excluir.Any(x => minuscula.Contains(x)))
                return null;

            var ruta = uri.AbsolutePath.ToLowerInvariant();
            if (ExtensionesDeRecurso.Any(ext => ruta.EndsWith(ext)))
                return null;

            var host = uri.Host.ToLowerInvariant();
            if (host.StartsWith("images.") || host.StartsWith("static."))
                return null;

            // Sin parámetros de seguimiento (trackingId, refId, etc.)
            var sinQuery = $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}";

            switch (plataforma)
            {
                case "LinkedIn":
                    // Las búsquedas (/jobs/search-results/) no tienen id de oferta: se descartan
                    var idLinkedIn = RegexIdLinkedIn.Match(ruta);
                    return idLinkedIn.Success
                        ? $"https://www.linkedin.com/jobs/view/{idLinkedIn.Groups[1].Value}/"
                        : null;

                case "Indeed":
                    var jk = RegexJkIndeed.Match(uri.Query);
                    if (jk.Success)
                        return $"https://{uri.Host}/viewjob?jk={jk.Groups[1].Value}";
                    return ruta.Contains("viewjob") ? sinQuery : null;

                case "Computrabajo":
                    // Ofertas: /ofertas-de-trabajo/oferta-de-... ; "/ofertaunica/" no cuenta
                    return ruta.Contains("/oferta-de-") ? sinQuery : null;

                default: // Glassdoor
                    return ruta.Contains("/job") ? sinQuery : null;
            }
        }
    }
}
