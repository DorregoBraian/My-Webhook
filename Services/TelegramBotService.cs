using My_Webhook.IServices;

namespace My_Webhook.Services
{
    // Escucha los botones de Telegram ("Me interesa" / "Descartar") y guarda la decisión.
    // Solo acepta respuestas del chat configurado en Telegram:ChatId.
    public class TelegramBotService(
        TelegramCliente telegram,
        IOfertasRepositorio repositorio,
        PostulacionService postulacion,
        ILogger<TelegramBotService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken ct)
        {
            if (!telegram.Configurado)
            {
                logger.LogWarning("Telegram no está configurado (BotToken o ChatId vacíos): el bot no se inicia.");
                return;
            }

            logger.LogInformation("Bot de Telegram escuchando los botones");
            long? offset = null;

            while (!ct.IsCancellationRequested)
            {
                try
                {
                    var actualizaciones = await telegram.ObtenerActualizacionesAsync(offset, ct);
                    foreach (var actualizacion in actualizaciones)
                    {
                        offset = actualizacion.UpdateId + 1;
                        if (actualizacion.CallbackQuery is { } boton)
                            await ProcesarBotonAsync(boton, ct);
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error al consultar Telegram. Reintento en 10 segundos.");
                    await Task.Delay(TimeSpan.FromSeconds(10), ct);
                }
            }
        }

        private async Task ProcesarBotonAsync(TelegramCliente.CallbackQuery boton, CancellationToken ct)
        {
            // Ignorar botones de cualquier otro chat
            if (boton.Message?.Chat.Id.ToString() != telegram.ChatId)
                return;

            var partes = (boton.Data ?? "").Split(':');
            if (partes.Length != 2 || !int.TryParse(partes[1], out var id))
            {
                await telegram.ResponderBotonAsync(boton.Id, "Botón no válido", ct);
                return;
            }

            var nuevoEstado = partes[0] switch
            {
                "aceptar" => "aprobada",
                "descartar" => "rechazada",
                _ => null,
            };
            if (nuevoEstado is null)
            {
                await telegram.ResponderBotonAsync(boton.Id, "Botón no válido", ct);
                return;
            }

            var guardado = await repositorio.RegistrarDecisionAsync(id, nuevoEstado, ct);
            logger.LogInformation("Decisión en la oferta {Id}: {Estado} (guardada: {Guardado})", id, nuevoEstado, guardado);

            await telegram.ResponderBotonAsync(boton.Id,
                guardado ? "Guardado" : "Esta oferta ya no está pendiente", ct);

            // "Me interesa": preparamos la postulación (captura de la oferta). No se envía nada.
            if (guardado && nuevoEstado == "aprobada")
                await PrepararPostulacionAsync(id, ct);
        }

        private async Task PrepararPostulacionAsync(int id, CancellationToken ct)
        {
            try
            {
                var oferta = await repositorio.ObtenerAsync(id, ct);
                if (oferta is null)
                    return;

                var resultado = await postulacion.PrepararAsync(oferta, ct);
                var pie =
                    $"Postulación preparada (NO enviada).\n" +
                    $"{oferta.Asunto}\n" +
                    $"Botón de postulación encontrado: {(resultado.BotonEncontrado ? "sí" : "no")}\n" +
                    $"{oferta.Url}";

                await telegram.EnviarFotoAsync(resultado.RutaCaptura, pie, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "No se pudo preparar la postulación de la oferta {Id}", id);
                await telegram.EnviarTextoAsync(
                    $"No pude preparar la postulación de la oferta {id}. Revisá el log.", ct);
            }
        }
    }
}
