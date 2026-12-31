namespace My_Webhook.DTOs
{
    // Una oferta encontrada por cualquier fuente (correo de alerta o API).
    // Los campos después de Fecha son opcionales: las alertas de Gmail no los traen.
    public record OfertaEncontrada(
        string Url,
        string Plataforma,
        string Asunto,
        DateTimeOffset Fecha,
        string? Titulo = null,
        string? Descripcion = null,
        string? Pais = null,
        string? Ciudades = null,
        string? Modalidad = null,
        string? Seniority = null,
        string? Categoria = null,
        string? Empresa = null,
        string? IdExterno = null,
        string? ModalidadRemota = null);
}
