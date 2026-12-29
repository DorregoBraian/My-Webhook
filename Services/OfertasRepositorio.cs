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
            IReadOnlyList<OfertaEncontrada> ofertas, CancellationToken ct)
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
                    ModalidadRemota = o.ModalidadRemota
                };
            }).ToList();

            db.Ofertas.AddRange(registros);
            await db.SaveChangesAsync(ct);
            return registros;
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
            return await db.Ofertas.FirstOrDefaultAsync(o => o.Id == id, ct);
        }
    }
}
