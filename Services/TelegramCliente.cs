using System.Net;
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
        private readonly HttpClient _http = new()
        {
            BaseAddress = new Uri("https://api.telegram.org/"),
            Timeout = TimeSpan.FromSeconds(60),
        };

        public string ChatId => _opciones.ChatId;

        public bool Configurado =>
            !string.IsNullOrWhiteSpace(_opciones.BotToken) && !string.IsNullOrWhiteSpace(_opciones.ChatId);

        // Envía la oferta con dos botones: "Me interesa" y "Descartar"
        public async Task EnviarOfertaAsync(OfertaRegistro oferta, CancellationToken ct)
        {
            var estado = oferta.Estado == "aceptada" ? "✅ Aceptada" : "⚠️ Revisar";
            var texto =
                $"<b>{H(oferta.Titulo ?? oferta.Asunto)}</b>\n" +
                $"{H(oferta.Plataforma)} · {H(oferta.Categoria ?? "-")} · {H(oferta.Seniority ?? "-")}\n" +
                $"📍 {H(oferta.Ciudades ?? oferta.Pais ?? "sin ubicación")}\n" +
                $"{estado}: {H(oferta.Motivo ?? "")}\n" +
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
                        }
                    }
                }
            };

            await PostAsync("sendMessage", cuerpo, ct);
        }

        // Lee las respuestas pendientes. "offset" indica desde qué update leer.
        public async Task<IReadOnlyList<Actualizacion>> ObtenerActualizacionesAsync(long? offset, CancellationToken ct)
        {
            // Solo pedimos los botones (callback_query); el JSON va codificado para la URL
            var solo = Uri.EscapeDataString("[\"callback_query\"]");
            var url = $"bot{_opciones.BotToken}/getUpdates?timeout=25&allowed_updates={solo}";
            if (offset is not null)
                url += $"&offset={offset}";

            var respuesta = await _http.GetFromJsonAsync<RespuestaActualizaciones>(url, ct);
            return respuesta?.Result ?? [];
        }

        // Quita el "reloj de arena" del botón en Telegram
        public Task ResponderBotonAsync(string callbackId, string texto, CancellationToken ct) =>
            PostAsync("answerCallbackQuery", new { callback_query_id = callbackId, text = texto }, ct);

        private async Task PostAsync(string metodo, object cuerpo, CancellationToken ct)
        {
            // No se registra la URL: contiene el token del bot
            using var respuesta = await _http.PostAsJsonAsync(
                $"bot{_opciones.BotToken}/{metodo}", cuerpo, OpcionesEnvio, ct);

            if (!respuesta.IsSuccessStatusCode)
            {
                var detalle = await respuesta.Content.ReadAsStringAsync(ct);
                logger.LogWarning("Telegram respondió {Codigo} en {Metodo}: {Detalle}",
                    (int)respuesta.StatusCode, metodo, detalle);
                respuesta.EnsureSuccessStatusCode();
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
