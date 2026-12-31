using Microsoft.EntityFrameworkCore;

namespace My_Webhook.Data
{
    public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        public DbSet<OfertaRegistro> Ofertas => Set<OfertaRegistro>();
        public DbSet<PuntuacionIa> PuntuacionesIa => Set<PuntuacionIa>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<OfertaRegistro>(e =>
            {
                e.ToTable("Ofertas");
                e.HasKey(o => o.Id);
                e.Property(o => o.Url).HasMaxLength(500).IsRequired();
                e.Property(o => o.Plataforma).HasMaxLength(50).IsRequired();
                e.Property(o => o.Asunto).HasMaxLength(300).IsRequired();
                e.Property(o => o.Estado).HasMaxLength(20).IsRequired();
                e.HasIndex(o => o.Url).IsUnique();
            });

            modelBuilder.Entity<PuntuacionIa>(e =>
            {
                e.ToTable("PuntuacionesIa");
                e.HasKey(p => p.Id);
                e.Property(p => p.FuenteCv).HasMaxLength(20).IsRequired();
                e.Property(p => p.Resumen).HasMaxLength(1000);
                e.Property(p => p.Modelo).HasMaxLength(100).IsRequired();
                e.Property(p => p.VersionCv).HasMaxLength(50).IsRequired();
                e.HasOne(p => p.Oferta!)
                    .WithMany(o => o.PuntuacionesIa)
                    .HasForeignKey(p => p.OfertaId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasIndex(p => new { p.OfertaId, p.FuenteCv });
            });
        }
    }
}
