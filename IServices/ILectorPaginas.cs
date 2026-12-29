namespace My_Webhook.IServices
{
    public interface ILectorPaginas
    {
        // Devuelve el HTML de la página ya cargada, o null si no se pudo leer
        Task<string?> ObtenerHtmlAsync(string url, CancellationToken ct);
    }
}
