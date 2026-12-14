namespace My_Webhook.Data
{
    // Una oferta guardada en la base de datos
    public class OfertaRegistro
    {
        public int Id { get; set; }
        public string Url { get; set; } = string.Empty;
        public string Plataforma { get; set; } = string.Empty;
        public string Asunto { get; set; } = string.Empty;
        public DateTimeOffset FechaAlerta { get; set; }
        public DateTimeOffset FechaRegistro { get; set; }
        public string Estado { get; set; } = "nueva";
    }
}
