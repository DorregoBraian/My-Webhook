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

        // Datos de la oferta. Son nulos en las ofertas que llegan solo por correo.
        public string? Titulo { get; set; }
        public string? Descripcion { get; set; }
        public string? Pais { get; set; }
        public string? Ciudades { get; set; }
        public string? Modalidad { get; set; }
        public string? Seniority { get; set; }
        public string? Categoria { get; set; }
        public string? IdExterno { get; set; }
        public string? ModalidadRemota { get; set; }
        public string? Empresa { get; set; }

        // Motivo de la decisión del filtro de ubicación
        public string? Motivo { get; set; }

        // Puntuaciones de compatibilidad con el CV calculadas por la IA local
        public List<PuntuacionIa> PuntuacionesIa { get; set; } = [];
    }
}
