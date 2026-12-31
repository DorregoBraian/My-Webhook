using System.Globalization;
using My_Webhook.IServices;
using My_Webhook.Services;

namespace My_Webhook
{
    public class Worker(
        ILogger<Worker> logger,
        IConfiguration config,
        IEnumerable<IFuenteOfertas> fuentes,
        IOfertasRepositorio repositorio,
        EnriquecedorOfertas enriquecedor,
        TelegramCliente telegram,
        IAiPuntuador puntuador,
        IFiltroUbicacion filtroUbicacion) : BackgroundService
    {
        private int _cicloEnCurso;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var valorHora = config["Ciclo:HoraEjecucion"];
            if (string.IsNullOrWhiteSpace(valorHora))
                valorHora = "08:00";

            if (!TimeOnly.TryParseExact(
                    valorHora,
                    "HH:mm",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var hora))
            {
                logger.LogError(
                    "La configuración Ciclo:HoraEjecucion es inválida: {ValorHora}. Se esperaba el formato HH:mm; el Worker no se iniciará.",
                    valorHora ?? "(ausente)");
                return;
            }

            var ejecutarAlIniciar = config.GetValue<bool>("Ciclo:EjecutarAlIniciar");

            logger.LogInformation("Worker iniciado. Ciclo diario a las {Hora}", hora);

            if (ejecutarAlIniciar)
            {
                await EjecutarCicloControladoAsync(stoppingToken);
            }

            while (!stoppingToken.IsCancellationRequested)
            {
                var espera = ProximaEjecucion(hora) - DateTime.Now;
                logger.LogInformation("Próxima ejecución en {Espera}", espera);

                await Task.Delay(espera, stoppingToken);
                await EjecutarCicloControladoAsync(stoppingToken);
            }
        }

        // Calcula la próxima hora de ejecución: hoy si aún no pasó, si no mañana.
        private static DateTime ProximaEjecucion(TimeOnly hora)
        {
            var ahora = DateTime.Now;
            var candidata = ahora.Date + hora.ToTimeSpan();
            return candidata > ahora ? candidata : candidata.AddDays(1);
        }

        private async Task EjecutarCicloControladoAsync(CancellationToken ct)
        {
            if (Interlocked.Exchange(ref _cicloEnCurso, 1) != 0)
            {
                logger.LogWarning("Se omitió un ciclo porque ya hay otro ciclo en ejecución.");
                return;
            }

            try
            {
                await EjecutarCicloAsync(ct);
            }
            finally
            {
                Volatile.Write(ref _cicloEnCurso, 0);
            }
        }

        // Avisa por Telegram solo de las ofertas aceptadas y de las que quedaron para revisar.
        // Un error al enviar un mensaje no corta el envío de los demás.
        private async Task AvisarPorTelegramAsync(IReadOnlyList<Data.OfertaRegistro> nuevas, CancellationToken ct)
        {
            if (!telegram.Configurado)
                return;

            foreach (var oferta in nuevas.Where(o => o.Estado is "aceptada" or "revisar"))
            {
                try
                {
                    await telegram.EnviarOfertaAsync(oferta, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "No se pudo enviar la oferta {Id} a Telegram", oferta.Id);
                }
            }
        }

        // Un ciclo: consulta cada fuente (Gmail, Get on Board) y guarda solo las ofertas nuevas.
        // Si una fuente falla, las demás igual se ejecutan.
        private async Task EjecutarCicloAsync(CancellationToken ct)
        {
            foreach (var fuente in fuentes)
            {
                var nombre = fuente.GetType().Name;
                try
                {
                    logger.LogInformation("Ciclo iniciado: buscando ofertas en {Fuente}", nombre);

                    var encontradas = await fuente.ObtenerOfertasAsync(ct);
                    logger.LogInformation("Ofertas encontradas en {Fuente}: {Cantidad}", nombre, encontradas.Count);

                    // Solo se leen las páginas de las ofertas que todavía no están guardadas
                    var sinGuardar = await repositorio.SoloNuevasAsync(encontradas, ct);
                    var completas = await enriquecedor.EnriquecerAsync(sinGuardar, ct);

                    // Puntuación IA local contra el CV (Ollama). Fallar no corta el flujo.
                    var puntuarTodas = config.GetValue<bool>("IA:PuntuarOfertasDescartadas");
                    var aPuntuar = puntuador.Habilitada
                        ? (puntuarTodas
                            ? completas
                            : completas.Where(o => filtroUbicacion.Evaluar(o).Estado is "aceptada" or "revisar").ToList())
                        : [];
                    var puntuaciones = await puntuador.PuntuarAsync(aPuntuar, ct);

                    var nuevas = await repositorio.GuardarNuevasAsync(completas, puntuaciones, ct);
                    logger.LogInformation("Ofertas nuevas guardadas de {Fuente}: {Cantidad}", nombre, nuevas.Count);

                    foreach (var oferta in nuevas)
                    {
                        logger.LogInformation("[{Plataforma}] {Estado} {Url} | {Asunto}",
                            oferta.Plataforma, oferta.Estado, oferta.Url, oferta.Asunto);
                    }

                    await AvisarPorTelegramAsync(nuevas, ct);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Error en la fuente {Fuente}", nombre);
                }
            }
        }
    }
}
