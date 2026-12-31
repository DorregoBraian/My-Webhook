using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using My_Webhook.Data;
using My_Webhook.DTOs;
using My_Webhook.IServices;

namespace My_Webhook.Services
{
    public class OfertasRepositorio(IDbContextFactory<AppDbContext> fabrica, IFiltroUbicacion filtro) : IOfertasRepositorio
    {
        // Estados que siguen pendientes de tu decisión
        private static readonly string[] EstadosPendientes = ["aceptada", "revisar"];

        public async Task<IReadOnlyList<OfertaRegistro>> GuardarNuevasAsync(
            IReadOnlyList<OfertaEncontrada> ofertas,
            IReadOnlyDictionary<string, ResultadoPuntuacionIa>? puntuaciones,
            CancellationToken ct)
        {
            if (ofertas.Count == 0)
                return [];

            await using var db = await fabrica.CreateDbContextAsync(ct);

            // Buscar cuáles URLs ya existen en la base
            var urls = ofertas.Select(o => o.Url).Distinct().ToList();
            var existentes = await db.Ofertas
                .Where(o => urls.Contains(o.Url))
                .Select(o => o.Url)
                .ToListAsync(ct);
            var conocidas = new HashSet<string>(existentes, StringComparer.OrdinalIgnoreCase);

            var nuevas = ofertas
                .Where(o => !conocidas.Contains(o.Url))
                .DistinctBy(o => o.Url, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var ahora = DateTimeOffset.Now;
            var registros = nuevas.Select(o =>
            {
                // Cada oferta nueva pasa por el filtro de ubicación antes de guardarse
                var decision = filtro.Evaluar(o);
                return new OfertaRegistro
                {
                    Url = o.Url,
                    Plataforma = o.Plataforma,
                    Asunto = o.Asunto.Length > 300 ? o.Asunto[..300] : o.Asunto,
                    FechaAlerta = o.Fecha,
                    FechaRegistro = ahora,
                    Estado = decision.Estado,
                    Motivo = decision.Motivo,
                    Titulo = o.Titulo,
                    Descripcion = o.Descripcion,
                    Pais = o.Pais,
                    Ciudades = o.Ciudades,
                    Modalidad = o.Modalidad,
                    Seniority = o.Seniority,
                    Categoria = o.Categoria,
                    IdExterno = o.IdExterno,
                    ModalidadRemota = o.ModalidadRemota,
                    Empresa = o.Empresa,
                };
            }).ToList();

            // Puntuación IA calculada antes de guardar: se crea junto con la oferta
            foreach (var registro in registros)
            {
                if (puntuaciones is not null && puntuaciones.TryGetValue(registro.Url, out var puntuacion))
                {
                    var evaluacion = CrearPuntuacion(registro.Id, puntuacion);
                    evaluacion.Oferta = registro;
                    registro.PuntuacionesIa.Add(evaluacion);
                }
            }

            db.Ofertas.AddRange(registros);
            await db.SaveChangesAsync(ct);
            return registros;
        }

        // Crea la fila de PuntuacionesIa a partir del resultado del modelo.
        // Las listas de fortalezas y brechas se guardan como JSON de textos cortos.
        private static PuntuacionIa CrearPuntuacion(int ofertaId, ResultadoPuntuacionIa puntuacion) => new()
        {
            OfertaId = ofertaId,
            FuenteCv = puntuacion.FuenteCv,
            Puntuacion = puntuacion.Puntuacion,
            Resumen = puntuacion.Resumen.Length > 1000 ? puntuacion.Resumen[..1000] : puntuacion.Resumen,
            Fortalezas = JsonSerializer.Serialize(puntuacion.Fortalezas),
            Brechas = JsonSerializer.Serialize(puntuacion.Brechas),
            Modelo = puntuacion.Modelo,
            VersionCv = puntuacion.VersionCv,
            Fecha = puntuacion.Fecha,
        };

        public async Task GuardarPuntuacionAsync(int ofertaId, ResultadoPuntuacionIa puntuacion, CancellationToken ct)
        {
            await using var db = await fabrica.CreateDbContextAsync(ct);

            db.PuntuacionesIa.Add(CrearPuntuacion(ofertaId, puntuacion));
            await db.SaveChangesAsync(ct);
        }

        public async Task<bool> RegistrarDecisionAsync(int id, string nuevoEstado, CancellationToken ct)
        {
            await using var db = await fabrica.CreateDbContextAsync(ct);

            var oferta = await db.Ofertas
                .FirstOrDefaultAsync(o => o.Id == id && EstadosPendientes.Contains(o.Estado), ct);
            if (oferta is null)
                return false;

            oferta.Estado = nuevoEstado;
            await db.SaveChangesAsync(ct);
            return true;
        }

        public async Task<IReadOnlyList<OfertaEncontrada>> SoloNuevasAsync(
            IReadOnlyList<OfertaEncontrada> ofertas, CancellationToken ct)
        {
            if (ofertas.Count == 0)
                return [];

            await using var db = await fabrica.CreateDbContextAsync(ct);

            var urls = ofertas.Select(o => o.Url).Distinct().ToList();
            var existentes = await db.Ofertas
                .Where(o => urls.Contains(o.Url))
                .Select(o => o.Url)
                .ToListAsync(ct);
            var conocidas = new HashSet<string>(existentes, StringComparer.OrdinalIgnoreCase);

            return ofertas
                .Where(o => !conocidas.Contains(o.Url))
                .DistinctBy(o => o.Url, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public async Task<OfertaRegistro?> ObtenerAsync(int id, CancellationToken ct)
        {
            await using var db = await fabrica.CreateDbContextAsync(ct);
            return await db.Ofertas
                .Include(o => o.PuntuacionesIa)
                .FirstOrDefaultAsync(o => o.Id == id, ct);
        }
    }
}
