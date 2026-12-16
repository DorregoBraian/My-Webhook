using My_Webhook.DTOs;

namespace My_Webhook.IServices
{
    // Decide si una oferta encaja con la ubicación y modalidad que buscas
    public interface IFiltroUbicacion
    {
        ResultadoUbicacion Evaluar(OfertaEncontrada oferta);
    }

    // Estado de la oferta según el filtro: "aceptada", "revisar" o "descartada"
    public record ResultadoUbicacion(string Estado, string Motivo);

    public static class EstadoUbicacion
    {
        public const string Aceptada = "aceptada";
        public const string Revisar = "revisar";
        public const string Descartada = "descartada";
    }
}
