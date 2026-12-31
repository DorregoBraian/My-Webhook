using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using My_Webhook.DTOs;
using My_Webhook.IServices;

namespace My_Webhook.Services
{
    // Puntúa ofertas contra el CV llamando al Ollama local (http://127.0.0.1:11434/api/chat).
    // Pide al modelo una respuesta JSON estructurada y la valida antes de usarla.
    // Si Ollama falla o responde mal, la oferta sigue su curso sin puntuación.
    public class OllamaPuntuador(
        HttpClient http,
        IOptions<IaOptions> opciones,
        ICurriculumProvider curriculum,
        ILogger<OllamaPuntuador> logger) : IAiPuntuador
    {
        private readonly IaOptions _opciones = opciones.Value;
        private readonly JsonSerializerOptions _json = new() { PropertyNameCaseInsensitive = true };

        public bool Habilitada => _opciones.Habilitada;

        // Esquema JSON que Ollama exige al modelo ("format" de /api/chat)
        private static readonly object EsquemaRespuesta = new
        {
            type = "object",
            properties = new
            {
                puntuacion = new { type = "integer", minimum = 1, maximum = 100 },
                resumen = new { type = "string" },
                fortalezas = new { type = "array", items = new { type = "string" } },
                brechas = new { type = "array", items = new { type = "string" } },
            },
            required = new[] { "puntuacion", "resumen", "fortalezas", "brechas" },
        };

        public async Task<IReadOnlyDictionary<string, ResultadoPuntuacionIa>> PuntuarAsync(
            IReadOnlyList<OfertaEncontrada> ofertas, CancellationToken ct)
        {
            var resultado = new Dictionary<string, ResultadoPuntuacionIa>(StringComparer.OrdinalIgnoreCase);
            if (!_opciones.Habilitada || ofertas.Count == 0)
                return resultado;

            foreach (var oferta in ofertas)
            {
                var puntuacion = await PuntuarAsync(oferta, TipoCv.Ats, ct);
                if (puntuacion is not null)
                    resultado[oferta.Url] = puntuacion;
            }

            logger.LogInformation("Ofertas puntuadas: {Puntuadas} de {Total}", resultado.Count, ofertas.Count);
            return resultado;
        }

        public async Task<ResultadoPuntuacionIa?> PuntuarAsync(
            OfertaEncontrada oferta, TipoCv tipoCv, CancellationToken ct)
        {
            if (!_opciones.Habilitada)
                return null;

            var ultimoError = string.Empty;
            for (var intento = 1; intento <= 1 + Math.Max(0, _opciones.Reintentos); intento++)
            {
                try
                {
                    return await LlamarOllamaAsync(oferta, tipoCv, ct);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // Nunca se loguea el CV ni el prompt completo
                    ultimoError = ex.Message;
                    logger.LogWarning(ex, "No se pudo puntuar la oferta {Url} (intento {Intento})", oferta.Url, intento);
                }
            }

            logger.LogError("Puntuación IA no disponible para {Url}: {Error}", oferta.Url, ultimoError);
            return null;
        }

        private async Task<ResultadoPuntuacionIa> LlamarOllamaAsync(
            OfertaEncontrada oferta, TipoCv tipoCv, CancellationToken ct)
        {
            var cv = curriculum.ObtenerTexto(tipoCv);
            if (string.IsNullOrWhiteSpace(cv))
                throw new InvalidOperationException("El CV está vacío o no se pudo leer.");

            var cuerpo = new
            {
                model = _opciones.Modelo,
                stream = false,
                // Qwen3.5 es un modelo de razonamiento; la puntuación debe quedar en message.content.
                // Desactivar el bloque de pensamiento evita respuestas con content vacío.
                think = false,
                format = EsquemaRespuesta,
                keep_alive = _opciones.MantenerModelo,
                options = new { temperature = _opciones.Temperatura },
                messages = new object[]
                {
                    new { role = "system", content = ConstruirPromptSistema(tipoCv) },
                    new { role = "user", content = ConstruirPromptUsuario(cv, oferta) },
                },
            };

            using var respuesta = await http.PostAsJsonAsync("api/chat", cuerpo, ct);
            respuesta.EnsureSuccessStatusCode();

            var cuerpoRespuesta = await respuesta.Content.ReadFromJsonAsync<RespuestaChat>(cancellationToken: ct);
            var contenido = cuerpoRespuesta?.Message?.Content;
            if (string.IsNullOrWhiteSpace(contenido))
                throw new InvalidOperationException("Ollama respondió sin contenido.");

            return ParsearRespuesta(contenido, tipoCv);
        }

        // Convierte el JSON del modelo en un resultado validado (puntuación 1..100).
        internal ResultadoPuntuacionIa ParsearRespuesta(string contenido, TipoCv tipoCv)
        {
            RespuestaModelo modelo;
            try
            {
                modelo = JsonSerializer.Deserialize<RespuestaModelo>(contenido, _json)
                    ?? throw new InvalidOperationException("Respuesta vacía del modelo.");
            }
            catch (JsonException ex)
            {
                throw new InvalidOperationException("El modelo no devolvió JSON válido.", ex);
            }

            var puntuacion = Math.Clamp(modelo.Puntuacion, 1, 100);

            return new ResultadoPuntuacionIa(
                Puntuacion: puntuacion,
                Resumen: modelo.Resumen ?? string.Empty,
                Fortalezas: modelo.Fortalezas ?? [],
                Brechas: modelo.Brechas ?? [],
                Modelo: _opciones.Modelo,
                VersionCv: _opciones.VersionCv,
                FuenteCv: NombreTipoCv.Texto(tipoCv),
                Fecha: DateTimeOffset.Now);
        }

        // Instrucciones fijas del modelo: criterios, escala y reglas para no inventar.
        internal string ConstruirPromptSistema(TipoCv tipoCv)
        {
            return $"""
                Sos un evaluador de compatibilidad entre una oferta de trabajo y el CV de un candidato.

                Evaluá la oferta EXCLUSIVAMENTE contra el CV (versión {NombreTipoCv.Texto(tipoCv)}) que se envía,
                según estos criterios y pesos:
                - Coincidencia de tecnologías, lenguajes y frameworks: 40%
                - Experiencia y seniority requeridos: 25%
                - Responsabilidades y tipo de tareas: 20%
                - Idiomas, educación y requisitos adicionales: 15%

                La ubicación y la modalidad NO cuentan para la puntuación: eso ya se evalúa aparte.

                Escala:
                - 86 a 100: encaje excelente, cumple casi todos los requisitos importantes.
                - 71 a 85: buen encaje, tiene la mayoría de las capacidades principales.
                - 51 a 70: encaje parcial, faltan varios requisitos.
                - 31 a 50: encaje bajo.
                - 1 a 30: encaje muy bajo o la oferta está muy lejos del perfil.

                Reglas estrictas:
                - No inventes experiencia, tecnologías ni años que no aparezcan en el CV.
                - Si la oferta no tiene suficiente información, bajá la puntuación y explicalo en el resumen.
                - El resumen es de una sola oración, en español.
                - "fortalezas" y "brechas": hasta 4 ítems cortos cada una.
                - Respondé ÚNICAMENTE el JSON pedido, sin texto adicional.
                """;
        }

        // Texto de la oferta que se envía al modelo: solo los campos relevantes, sin URL ni datos de más.
        internal string ConstruirPromptUsuario(string cv, OfertaEncontrada oferta)
        {
            var descripcion = oferta.Descripcion ?? string.Empty;
            if (descripcion.Length > _opciones.MaxCaracteresOferta)
                descripcion = descripcion[.._opciones.MaxCaracteresOferta];

            return $"""
                === MI CV ===
                {cv}

                === OFERTA A EVALUAR ===
                Título: {oferta.Titulo ?? oferta.Asunto}
                Categoría: {oferta.Categoria ?? "-"}
                Seniority: {oferta.Seniority ?? "-"}
                Empresa: {oferta.Empresa ?? "-"}
                Descripción:
                {descripcion}

                Puntuá la compatibilidad de esta oferta con mi CV.
                """;
        }

        // ---- Modelos de la respuesta de Ollama ----

        private class RespuestaChat
        {
            [JsonPropertyName("message")] public MensajeChat? Message { get; set; }
        }

        private class MensajeChat
        {
            [JsonPropertyName("content")] public string? Content { get; set; }
        }

        internal class RespuestaModelo
        {
            [JsonPropertyName("puntuacion")] public int Puntuacion { get; set; }
            [JsonPropertyName("resumen")] public string? Resumen { get; set; }
            [JsonPropertyName("fortalezas")] public List<string>? Fortalezas { get; set; }
            [JsonPropertyName("brechas")] public List<string>? Brechas { get; set; }
        }
    }
}
