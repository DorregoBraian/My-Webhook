using My_Webhook.IServices;

namespace My_Webhook
{
    public class Worker(ILogger<Worker> logger, IConfiguration config, IAlertasGmail alertas) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var hora = TimeOnly.Parse(config["Ciclo:HoraEjecucion"] ?? "08:00");
            var ejecutarAlIniciar = config.GetValue<bool>("Ciclo:EjecutarAlIniciar");

            logger.LogInformation("Worker iniciado. Ciclo diario a las {Hora}", hora);

            if (ejecutarAlIniciar)
            {
                await EjecutarCicloAsync(stoppingToken);
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                var espera = ProximaEjecucion(hora) - DateTime.Now;
                logger.LogInformation("Próxima ejecución en {Espera}", espera);

                await Task.Delay(espera, stoppingToken);
                await EjecutarCicloAsync(stoppingToken);
            }
        }

        // Calcula la próxima hora de ejecución: hoy si aún no pasó, si no mañana.
        private static DateTime ProximaEjecucion(TimeOnly hora)
        {
            var ahora = DateTime.Now;
            var candidata = ahora.Date + hora.ToTimeSpan();
            return candidata > ahora ? candidata : candidata.AddDays(1);
        }

        // Un ciclo: lee las alertas de Gmail y registra las ofertas encontradas.
        private async Task EjecutarCicloAsync(CancellationToken ct)
        {
            try
            {
                logger.LogInformation("Ciclo iniciado: buscando alertas en Gmail");

                var ofertas = await alertas.ObtenerOfertasAsync(ct);
                logger.LogInformation("Ofertas encontradas: {Cantidad}", ofertas.Count);

                foreach (var oferta in ofertas)
                {
                    logger.LogInformation("[{Plataforma}] {Url} | {Asunto}",
                        oferta.Plataforma, oferta.Url, oferta.Asunto);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Error en el ciclo");
            }
        }
    }
}
