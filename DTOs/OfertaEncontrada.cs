namespace My_Webhook.DTOs
{
    // Una oferta extraída de un correo de alerta
    public record OfertaEncontrada(
        string Url,
        string Plataforma,
        string Asunto,
        DateTimeOffset Fecha);
}
