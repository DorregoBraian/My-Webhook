namespace My_Webhook.Data
{
    // Puntuación de compatibilidad entre una oferta y el CV, calculada por la IA local.
    // Una oferta puede tener varias puntuaciones (por ejemplo una con el CV ATS y otra con el Visual).
    public class PuntuacionIa
    {
        public int Id { get; set; }

        // Oferta evaluada
        public int OfertaId { get; set; }
        public OfertaRegistro? Oferta { get; set; }

        // "ATS" o "Visual"
        public string FuenteCv { get; set; } = string.Empty;

        // Puntuación de 1 a 100
        public int Puntuacion { get; set; }

        // Explicación corta del porqué de la puntuación
        public string? Resumen { get; set; }

        // Puntos a favor, guardados como JSON (lista de textos cortos)
        public string? Fortalezas { get; set; }

        // Requisitos que el CV no cubre, guardados como JSON
        public string? Brechas { get; set; }

        // Modelo de Ollama usado (ej. "qwen3.5:9b")
        public string Modelo { get; set; } = string.Empty;

        // Versión del texto del CV usado en la evaluación
        public string VersionCv { get; set; } = string.Empty;

        public DateTimeOffset Fecha { get; set; }
    }
}
