using My_Webhook.Data;
using My_Webhook.DTOs;

namespace My_Webhook.IServices
{
    public interface IOfertasRepositorio
    {
        // Guarda solo las ofertas que aún no existen y devuelve las recién guardadas (con su Id).
        // "puntuaciones" trae la puntuación IA por URL de oferta (puede venir vacía).
        Task<IReadOnlyList<OfertaRegistro>> GuardarNuevasAsync(
            IReadOnlyList<OfertaEncontrada> ofertas,
            IReadOnlyDictionary<string, ResultadoPuntuacionIa>? puntuaciones,
            CancellationToken ct);

        // Guarda una puntuación IA nueva para una oferta ya guardada (ej. análisis con CV visual).
        Task GuardarPuntuacionAsync(int ofertaId, ResultadoPuntuacionIa puntuacion, CancellationToken ct);

        // Registra la decisión del usuario (aprobada o rechazada). Solo si la oferta sigue pendiente.
        Task<bool> RegistrarDecisionAsync(int id, string nuevoEstado, CancellationToken ct);

        // Devuelve solo las ofertas cuya URL todavía no está guardada
        Task<IReadOnlyList<OfertaEncontrada>> SoloNuevasAsync(
            IReadOnlyList<OfertaEncontrada> ofertas, CancellationToken ct);

        // Devuelve la oferta por su Id (o null si no existe)
        Task<OfertaRegistro?> ObtenerAsync(int id, CancellationToken ct);
    }
}
