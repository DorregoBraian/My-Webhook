namespace My_Webhook.DTOs
{
    // Sección "Postulacion" de appsettings.json
    public class PostulacionOptions
    {
        // true: Chromium sin ventana. false: se ve el navegador (útil para depurar)
        public bool Headless { get; set; } = true;

        // Carpeta (relativa al proyecto) donde se guardan las capturas de las ofertas
        public string CarpetaCapturas { get; set; } = "capturas";

        // Tiempo máximo para cargar la página de la oferta
        public int TimeoutSegundos { get; set; } = 45;
    }
}
