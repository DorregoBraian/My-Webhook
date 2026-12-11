namespace My_Webhook.DTOs
{
    // Mapea la sección "Gmail" de appsettings.json
    public class GmailOptions
    {
        public string ClientSecretPath { get; set; } = "secrets/client_secret.json";
        public string TokenFolder { get; set; } = "secrets/token";
        public string Consulta { get; set; } = string.Empty;
        public int MaxMensajes { get; set; } = 50;
    }
}
