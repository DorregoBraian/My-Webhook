namespace My_Webhook.DTOs
{
    // Sección "Lectura" de appsettings.json: cómo se leen las páginas de las ofertas de Gmail
    public class LecturaOptions
    {
        // false: no se abre ninguna página; las ofertas de Gmail quedan sin datos extra
        public bool Habilitada { get; set; } = true;

        // true: Chromium sin ventana
        public bool Headless { get; set; } = true;

        // Máximo de páginas que se abren en cada ciclo (para no abusar de los sitios)
        public int MaxPaginasPorCiclo { get; set; } = 20;

        // Pausa entre una página y la siguiente
        public int PausaSegundos { get; set; } = 3;

        // Tiempo máximo para cargar cada página
        public int TimeoutSegundos { get; set; } = 30;
    }
}
