using Microsoft.EntityFrameworkCore;
using My_Webhook.Data;
using My_Webhook.DTOs;
using My_Webhook.IServices;

namespace My_Webhook.Services
{
    public class OfertasRepositorio(IDbContextFactory<AppDbContext> fabrica) : IOfertasRepositorio
    {
        public async Task<IReadOnlyList<OfertaEncontrada>> GuardarNuevasAsync(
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
            db.Ofertas.AddRange(nuevas.Select(o => new OfertaRegistro
            {
                Url = o.Url,
                Plataforma = o.Plataforma,
                Asunto = o.Asunto.Length > 300 ? o.Asunto[..300] : o.Asunto,
                FechaAlerta = o.Fecha,
                FechaRegistro = ahora,
                Estado = "nueva",
                Titulo = o.Titulo,
                Descripcion = o.Descripcion,
                Pais = o.Pais,
                Ciudades = o.Ciudades,
                Modalidad = o.Modalidad,
                Seniority = o.Seniority,
                Categoria = o.Categoria,
                IdExterno = o.IdExterno
            }));

            await db.SaveChangesAsync(ct);
            return nuevas;
        }
    }
}
