using My_Webhook.DTOs;

namespace My_Webhook.IServices
{
    public interface IOfertasRepositorio
    {
        // Guarda solo las ofertas que aún no existen y devuelve esas nuevas.
        Task<IReadOnlyList<OfertaEncontrada>> GuardarNuevasAsync(
            IReadOnlyList<OfertaEncontrada> ofertas, CancellationToken ct);
    }
}
