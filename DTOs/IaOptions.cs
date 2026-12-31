namespace My_Webhook.DTOs
{
    // Configuración de la puntuación con IA local (sección "IA").
    // El CV y las ofertas solo viajan al Ollama de la propia PC, nunca a un servicio externo.
    public class IaOptions
    {
        public bool Habilitada { get; set; } = true;

        // Ollama
        public string OllamaBaseUrl { get; set; } = "http://127.0.0.1:11434/";
        public string Modelo { get; set; } = "qwen3.5:9b";
        public int TimeoutSegundos { get; set; } = 180;
        public double Temperatura { get; set; } = 0;
        // Cuánto tiempo deja Ollama el modelo cargado después de la última llamada (ej. "10m", "5m", "0")
        public string MantenerModelo { get; set; } = "10m";
        public int Reintentos { get; set; } = 1;

        // CV: rutas relativas a la raíz del proyecto. La carpeta "Data CV" está ignorada por Git.
        public string RutaCvAts { get; set; } = "Data CV/CV-Braian-Dorrego-ATS.pdf";
        public string RutaCvVisual { get; set; } = "Data CV/CV-Braian-Dorrego-Visual.pdf";
        // Identifica la versión del texto del CV para saber con qué perfil se puntuó cada oferta
        public string VersionCv { get; set; } = "cv-2026-12";

        // Límites de texto enviado al modelo (el CV se recorta si es más largo)
        public int MaxCaracteresCv { get; set; } = 8000;
        public int MaxCaracteresOferta { get; set; } = 6000;

        // Si es false, solo se puntúan las ofertas que queden "aceptada" o "revisar"
        public bool PuntuarOfertasDescartadas { get; set; }
    }
}
