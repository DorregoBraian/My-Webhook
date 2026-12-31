using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using My_Webhook.Data;
using My_Webhook.DTOs;

namespace My_Webhook.Services
{
    // Habla con la API de Telegram: envía mensajes con botones y lee las respuestas de los botones.
    public class TelegramCliente(IOptions<TelegramOptions> opciones, ILogger<TelegramCliente> logger)
    {
        private static readonly JsonSerializerOptions OpcionesEnvio = new()
        {
            // Telegram espera los nombres tal como están (chat_id, reply_markup...)
            PropertyNamingPolicy = null,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        };

        private readonly TelegramOptions _opciones = opciones.Value;
        // Usar HttpClient sin BaseAddress para evitar conflictos con URLs de Telegram que empiezan con /bot{token}
        // y construimos las URLs completas manualmente
        private readonly HttpClient _http = new()
        {
            Timeout = TimeSpan.FromSeconds(60),
        };
        private readonly string _baseTelegramUrl = "https://api.telegram.org";

        public string ChatId => _opciones.ChatId;

        public bool Configurado =>
            !string.IsNullOrWhiteSpace(_opciones.BotToken) && !string.IsNullOrWhiteSpace(_opciones.ChatId);

        // Envía la oferta con botones: "Me interesa", "Descartar" y "Analizar con CV visual".
        public async Task EnviarOfertaAsync(OfertaRegistro oferta, CancellationToken ct)
        {
            var estado = oferta.Estado == "aceptada" ? "✅ Aceptada" : "⚠️ Revisar";
            var texto =
                $"<b>{H(oferta.Titulo ?? oferta.Asunto)}</b>\n" +
                $"{H(oferta.Plataforma)} · {H(oferta.Categoria ?? "-")} · {H(oferta.Seniority ?? "-")}\n" +
                $"📍 {H(oferta.Ciudades ?? oferta.Pais ?? "sin ubicación")}\n" +
                $"{estado}: {H(oferta.Motivo ?? "")}\n" +
                TextoPuntuacion(oferta) +
                H(oferta.Url);

            var cuerpo = new
            {
                chat_id = _opciones.ChatId,
                text = texto,
                parse_mode = "HTML",
                disable_web_page_preview = true,
                reply_markup = new
                {
                    inline_keyboard = new[]
                    {
                        new[]
                        {
                            new { text = "✅ Me interesa", callback_data = $"aceptar:{oferta.Id}" },
                            new { text = "❌ Descartar", callback_data = $"descartar:{oferta.Id}" },
                        },
                        new[]
                        {
                            new { text = "🤖 Analizar con CV visual", callback_data = $"visual:{oferta.Id}" },
                        }
                    }
                }
            };

            await PostAsync("sendMessage", cuerpo, ct);
        }

        // Línea de compatibilidad con el CV: la puntuación ATS (o "no disponible").
        // La puntuación con CV visual se agrega aparte, como mensaje propio.
        private static string TextoPuntuacion(OfertaRegistro oferta)
        {
            var puntuacion = oferta.PuntuacionesIa?
                .Where(p => p.FuenteCv == "ATS")
                .OrderByDescending(p => p.Fecha)
                .FirstOrDefault();

            if (puntuacion is null)
                return "🤖 Compatibilidad con mi CV: no disponible\n";

            var texto = $"🤖 Compatibilidad con mi CV: {puntuacion.Puntuacion}/100";
            if (!string.IsNullOrWhiteSpace(puntuacion.Resumen))
                texto += $"\n💡 {H(puntuacion.Resumen)}";
            return texto + "\n";
        }

        // Envía solo la puntuación con CV visual de una oferta (respuesta al botón).
        public Task EnviarPuntuacionVisualAsync(int ofertaId, string titulo, DTOs.ResultadoPuntuacionIa resultado, CancellationToken ct)
        {
            var texto =
                $"🤖 <b>{H(titulo)}</b>\n" +
                $"Puntuación con CV visual: {resultado.Puntuacion}/100";
            if (!string.IsNullOrWhiteSpace(resultado.Resumen))
                texto += $"\n💡 {H(resultado.Resumen)}";
            return PostAsync("sendMessage", new
            {
                chat_id = _opciones.ChatId,
                text = texto,
                parse_mode = "HTML",
                disable_web_page_preview = true,
                reply_markup = new
                {
                    inline_keyboard = new[]
                    {
                        new[]
                        {
                            new { text = "✅ Me interesa", callback_data = $"aceptar:{ofertaId}" },
                            new { text = "❌ Descartar", callback_data = $"descartar:{ofertaId}" },
                        }
                    }
                }
            }, ct);
        }

        // Lee las respuestas pendientes. "offset" indica desde qué update leer.
        public async Task<IReadOnlyList<Actualizacion>> ObtenerActualizacionesAsync(long? offset, CancellationToken ct)
        {
            // Construimos URL absoluta manualmente para evitar problemas con HttpClient BaseAddress
            var url = $"{_baseTelegramUrl}/bot{_opciones.BotToken}/getUpdates?timeout=25&allowed_updates=callback_query";
            if (offset is not null)
                url += $"&offset={offset}";

            var respuesta = await _http.GetFromJsonAsync<RespuestaActualizaciones>(new Uri(url), ct);
            return respuesta?.Result ?? [];
        }

        // Quita el "reloj de arena" del botón en Telegram
        public Task ResponderBotonAsync(string callbackId, string texto, CancellationToken ct) =>
            PostAsync("answerCallbackQuery", new { callback_query_id = callbackId, text = texto }, ct);

        // Envía un mensaje de texto plano (sin formato)
        public Task EnviarTextoAsync(string texto, CancellationToken ct) =>
            PostAsync("sendMessage", new { chat_id = _opciones.ChatId, text = texto, disable_web_page_preview = true }, ct);

        // Envía una foto (por ejemplo la captura de la oferta) con un texto de pie.
        public async Task EnviarFotoAsync(string rutaFoto, string pie, CancellationToken ct)
        {
            var bytes = await File.ReadAllBytesAsync(rutaFoto, ct);

            // Se crea el contenido en cada intento: HttpClient lo libera al enviarlo
            HttpContent CrearContenido()
            {
                var contenido = new MultipartFormDataContent
                {
                    { new StringContent(_opciones.ChatId), "chat_id" },
                    { new StringContent(pie), "caption" },
                };
                var archivo = new ByteArrayContent(bytes);
                archivo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
                contenido.Add(archivo, "photo", Path.GetFileName(rutaFoto));
                return contenido;
            }

            await PostConReintentosAsync("sendPhoto", CrearContenido, ct);
        }

        private const int MaxIntentos = 3;

        private Task PostAsync(string metodo, object cuerpo, CancellationToken ct) =>
            PostConReintentosAsync(metodo, () => JsonContent.Create(cuerpo, options: OpcionesEnvio), ct);

        // Reintenta errores de red, 429 (demasiadas llamadas) y 5xx. Otros errores 4xx no se reintentan.
        private async Task PostConReintentosAsync(string metodo, Func<HttpContent> crearContenido, CancellationToken ct)
        {
            for (var intento = 1; ; intento++)
            {
                var (exito, transitorio, espera) = await IntentarPostAsync(metodo, crearContenido(), intento, ct);
                if (exito)
                    return;

                if (!transitorio || intento >= MaxIntentos)
                    throw new HttpRequestException($"Telegram no respondió bien a {metodo} tras {intento} intento(s).");

                logger.LogWarning("Reintento {Intento} de {Metodo} en {Espera}", intento + 1, metodo, espera);
                await Task.Delay(espera, ct);
            }
        }

        private async Task<(bool Exito, bool Transitorio, TimeSpan Espera)> IntentarPostAsync(
            string metodo, HttpContent contenido, int intento, CancellationToken ct)
        {
            try
            {
                // Construimos URL absoluta manualmente
                using var respuesta = await _http.PostAsync(new Uri($"{_baseTelegramUrl}/bot{_opciones.BotToken}/{metodo}"), contenido, ct);
                if (respuesta.IsSuccessStatusCode)
                    return (true, false, TimeSpan.Zero);

                var codigo = (int)respuesta.StatusCode;
                var detalle = await respuesta.Content.ReadAsStringAsync(ct);
                logger.LogWarning("Telegram respondió {Codigo} en {Metodo} (intento {Intento}): {Detalle}",
                    codigo, metodo, intento, detalle);

                var transitorio = codigo == 429 || codigo >= 500;
                var espera = respuesta.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(3 * intento);
                return (false, transitorio, espera);
            }
            catch (HttpRequestException ex)
            {
                logger.LogWarning(ex, "Error de red con Telegram en {Metodo} (intento {Intento})", metodo, intento);
                return (false, true, TimeSpan.FromSeconds(3 * intento));
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                // Tiempo de espera agotado (no es cancelación del servicio)
                logger.LogWarning("Tiempo agotado con Telegram en {Metodo} (intento {Intento})", metodo, intento);
                return (false, true, TimeSpan.FromSeconds(3 * intento));
            }
        }

        // Escapa el texto para el modo HTML de Telegram
        private static string H(string? texto) => WebUtility.HtmlEncode(texto ?? "");

        // ---- Respuesta de getUpdates ----

        private class RespuestaActualizaciones
        {
            [JsonPropertyName("result")] public List<Actualizacion>? Result { get; set; }
        }

        public class Actualizacion
        {
            [JsonPropertyName("update_id")] public long UpdateId { get; set; }
            [JsonPropertyName("callback_query")] public CallbackQuery? CallbackQuery { get; set; }
        }

        public class CallbackQuery
        {
            [JsonPropertyName("id")] public string Id { get; set; } = string.Empty;
            [JsonPropertyName("data")] public string? Data { get; set; }
            [JsonPropertyName("message")] public MensajeTelegram? Message { get; set; }
        }

        public class MensajeTelegram
        {
            [JsonPropertyName("chat")] public ChatTelegram Chat { get; set; } = new();
        }

        public class ChatTelegram
        {
            [JsonPropertyName("id")] public long Id { get; set; }
        }
    }
}
