using My_Webhook.DTOs;
using My_Webhook.IServices;

namespace My_Webhook.Services
{
    // Escucha los botones de Telegram ("Me interesa" / "Descartar") y guarda la decisión.
    // Solo acepta respuestas del chat configurado en Telegram:ChatId.
    public class TelegramBotService(
        TelegramCliente telegram,
        IOfertasRepositorio repositorio,
        PostulacionService postulacion,
        IAiPuntuador puntuador,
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

            // Botón puntual: volver a puntuar la oferta con el CV visual
            if (partes[0] == "visual")
            {
                await AnalizarConCvVisualAsync(boton.Id, id, ct);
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

        // Puntúa una oferta ya guardada con el CV visual y manda el resultado por Telegram.
        private async Task AnalizarConCvVisualAsync(string callbackId, int id, CancellationToken ct)
        {
            if (!puntuador.Habilitada)
            {
                await telegram.ResponderBotonAsync(callbackId, "La IA está deshabilitada en la configuración", ct);
                return;
            }

            await telegram.ResponderBotonAsync(callbackId, "Analizando con el CV visual...", ct);

            try
            {
                var oferta = await repositorio.ObtenerAsync(id, ct);
                if (oferta is null)
                {
                    await telegram.EnviarTextoAsync($"No encontré la oferta {id}.", ct);
                    return;
                }

                var resultado = await puntuador.PuntuarAsync(AOfertaEncontrada(oferta), TipoCv.Visual, ct);
                if (resultado is null)
                {
                    await telegram.EnviarTextoAsync(
                        $"No pude puntuar la oferta {id} con el CV visual. ¿Está encendido Ollama?", ct);
                    return;
                }

                await repositorio.GuardarPuntuacionAsync(id, resultado, ct);

                // Se envía el resultado recién calculado
                await telegram.EnviarPuntuacionVisualAsync(
                    oferta.Id, oferta.Titulo ?? oferta.Asunto, resultado, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "No se pudo analizar la oferta {Id} con el CV visual", id);
                await telegram.EnviarTextoAsync(
                    $"No pude analizar la oferta {id} con el CV visual. Revisá el log.", ct);
            }
        }

        // Reconstruye la oferta encontrada a partir del registro guardado, para volver a puntuarla.
        private static OfertaEncontrada AOfertaEncontrada(Data.OfertaRegistro o) => new(
            Url: o.Url,
            Plataforma: o.Plataforma,
            Asunto: o.Asunto,
            Fecha: o.FechaAlerta,
            Titulo: o.Titulo,
            Descripcion: o.Descripcion,
            Pais: o.Pais,
            Ciudades: o.Ciudades,
            Modalidad: o.Modalidad,
            Seniority: o.Seniority,
            Categoria: o.Categoria,
            Empresa: o.Empresa,
            IdExterno: o.IdExterno,
            ModalidadRemota: o.ModalidadRemota);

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
