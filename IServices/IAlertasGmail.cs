using My_Webhook.DTOs;

namespace My_Webhook.IServices
{
    public interface IAlertasGmail
    {
        Task<IReadOnlyList<OfertaEncontrada>> ObtenerOfertasAsync(CancellationToken ct);
    }
}
