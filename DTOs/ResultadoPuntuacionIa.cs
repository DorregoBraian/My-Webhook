namespace My_Webhook.DTOs
{
    // Qué CV se usó para puntuar
    public enum TipoCv
    {
        Ats,
        Visual,
    }

    public static class NombreTipoCv
    {
        public static string Texto(TipoCv tipo) => tipo switch
        {
            TipoCv.Ats => "ATS",
            TipoCv.Visual => "Visual",
            _ => tipo.ToString(),
        };
    }

    // Resultado de evaluar una oferta contra el CV con el modelo local.
    // Puntuacion va de 1 a 100. Nunca es 0: si el modelo falla, no hay resultado.
    public record ResultadoPuntuacionIa(
        int Puntuacion,
        string Resumen,
        IReadOnlyList<string> Fortalezas,
        IReadOnlyList<string> Brechas,
        string Modelo,
        string VersionCv,
        string FuenteCv,
        DateTimeOffset Fecha);
}
