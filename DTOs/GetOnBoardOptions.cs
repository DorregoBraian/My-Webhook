namespace My_Webhook.DTOs
{
    // Configuración de la búsqueda en la API pública de Get on Board (sección "GetOnBoard")
    public class GetOnBoardOptions
    {
        public bool Habilitado { get; set; } = true;
        public string BaseUrl { get; set; } = "https://www.getonbrd.com/api/v0/";
        public string Idioma { get; set; } = "es";
        public int PorPagina { get; set; } = 50;
        public int MaxPaginas { get; set; } = 2;
        public List<BusquedaGetOnBoard> Busquedas { get; set; } = [];
    }

    public class BusquedaGetOnBoard
    {
        // "stack" o "junior"
        public string Categoria { get; set; } = string.Empty;
        public string Palabra { get; set; } = string.Empty;
        // true: solo remotas (remote=true). false: se usa Pais para ofertas presenciales/híbridas.
        public bool Remoto { get; set; }
        // Código de país ISO de dos letras (ej. "ar"). Solo se usa cuando Remoto es false.
        public string? Pais { get; set; }
    }
}
