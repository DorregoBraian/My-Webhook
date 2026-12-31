using My_Webhook.DTOs;

namespace My_Webhook.IServices
{
    // Puntúa ofertas contra el CV usando el modelo local de Ollama.
    // Nunca lanza excepciones por fallas de Ollama: devuelve null y el flujo continúa.
    public interface IAiPuntuador
    {
        // Puntúa una lista de ofertas con el CV ATS. Devuelve un mapa por URL.
        // Si una oferta no se pudo puntuar, no aparece en el diccionario.
        Task<IReadOnlyDictionary<string, ResultadoPuntuacionIa>> PuntuarAsync(
            IReadOnlyList<OfertaEncontrada> ofertas, CancellationToken ct);

        // Puntúa una sola oferta con el CV indicado (ATS o Visual). Null si falla.
        Task<ResultadoPuntuacionIa?> PuntuarAsync(
            OfertaEncontrada oferta, TipoCv tipoCv, CancellationToken ct);

        // True si la IA está encendida en la configuración
        bool Habilitada { get; }
    }
}
