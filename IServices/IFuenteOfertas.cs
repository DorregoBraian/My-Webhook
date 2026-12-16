using My_Webhook.DTOs;

namespace My_Webhook.IServices
{
    // Cualquier origen de ofertas (Gmail, Get on Board, etc.)
    public interface IFuenteOfertas
    {
        Task<IReadOnlyList<OfertaEncontrada>> ObtenerOfertasAsync(CancellationToken ct);
    }
}
