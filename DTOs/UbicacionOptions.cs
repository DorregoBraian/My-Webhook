namespace My_Webhook.DTOs
{
    // Configuración de la sección "Ubicacion" de appsettings.json
    public class UbicacionOptions
    {
        // Punto de referencia (tu casa)
        public double Latitud { get; set; }
        public double Longitud { get; set; }

        // Dentro de este radio en Buenos Aires: remoto, híbrido o presencial
        public double RadioKmPresencialOHibrido { get; set; } = 35;

        // Códigos ISO de dos letras: ofertas en inglés solo se aceptan desde estos países
        public List<string> PaisesHispanohablantes { get; set; } = [];
    }

    // Una localidad del archivo Datos/localidades.json
    public record Localidad(
        string Nombre,
        string Provincia,
        string Pais,
        double Latitud,
        double Longitud,
        List<string>? Alias = null);
}
