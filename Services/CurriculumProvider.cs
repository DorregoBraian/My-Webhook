using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using My_Webhook.DTOs;
using My_Webhook.IServices;
using UglyToad.PdfPig;

namespace My_Webhook.Services
{
    // Lee el CV en PDF, extrae el texto con PdfPig y lo deja limpio para el prompt.
    // El texto se lee una sola vez y queda en memoria (el PDF no cambia durante la ejecución).
    public class CurriculumProvider(IOptions<IaOptions> opciones, ILogger<CurriculumProvider> logger) : ICurriculumProvider
    {
        private readonly IaOptions _opciones = opciones.Value;
        private readonly Dictionary<TipoCv, string> _cacheo = [];

        // Devuelve el texto limpio del CV indicado, recortado al máximo de caracteres configurado.
        public string ObtenerTexto(TipoCv tipo)
        {
            if (!_cacheo.TryGetValue(tipo, out var texto))
            {
                var ruta = ResolverRuta(tipo == TipoCv.Ats ? _opciones.RutaCvAts : _opciones.RutaCvVisual);

                texto = LimpiarTexto(ExtraerTextoPdf(ruta));
                _cacheo[tipo] = texto;
                logger.LogInformation("CV {Tipo} cargado: {Caracteres} caracteres desde {Ruta}",
                    NombreTipoCv.Texto(tipo), texto.Length, ruta);
            }

            return texto.Length > _opciones.MaxCaracteresCv
                ? texto[.._opciones.MaxCaracteresCv]
                : texto;
        }

        // Resuelve rutas absolutas y relativas tanto con "dotnet run" como con un ejecutable publicado.
        // Para rutas relativas busca desde el directorio de ejecución y sus padres hasta hallar el archivo.
        private static string ResolverRuta(string rutaConfigurada)
        {
            if (Path.IsPathFullyQualified(rutaConfigurada))
                return rutaConfigurada;

            for (var directorio = new DirectoryInfo(AppContext.BaseDirectory);
                 directorio is not null;
                 directorio = directorio.Parent)
            {
                var candidata = Path.Combine(directorio.FullName, rutaConfigurada);
                if (File.Exists(candidata))
                    return candidata;
            }

            return Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, rutaConfigurada));
        }

        // Extrae el texto de todas las páginas del PDF.
        private static string ExtraerTextoPdf(string ruta)
        {
            using var documento = PdfDocument.Open(ruta);
            var paginas = documento.GetPages()
                .Select(p => p.Text)
                .Where(t => !string.IsNullOrWhiteSpace(t));
            return string.Join("\n", paginas);
        }

        // Limpieza del texto del CV:
        // - normaliza espacios y saltos de línea
        // - quita líneas con datos personales (teléfono, email, dirección) que el modelo no necesita
        internal static string LimpiarTexto(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return string.Empty;

            var lineas = RegexEspacios.Replace(texto, " ")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            var limpias = lineas.Where(l => !ContieneDatoPersonal(l));
            return string.Join('\n', limpias).Trim();
        }

        private static bool ContieneDatoPersonal(string linea) =>
            RegexEmail.IsMatch(linea) || RegexTelefono.IsMatch(linea);

        // Correo electrónico
        private static readonly Regex RegexEmail =
            new(@"[\w.+-]+@[\w-]+\.[\w.]+", RegexOptions.Compiled);

        // Teléfono: +54 9 11 5555 5555, (011) 5555-5555, 15-5555-5555, etc.
        private static readonly Regex RegexTelefono = new(
            @"(\+\d{1,3}[\s-]?)?(\(?\d{2,4}\)?[\s-]?)?\d{3,4}[\s-]?\d{4}",
            RegexOptions.Compiled);

        private static readonly Regex RegexEspacios = new(@"[ \t]+", RegexOptions.Compiled);
    }
}
