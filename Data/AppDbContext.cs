using Microsoft.EntityFrameworkCore;

namespace My_Webhook.Data
{
    public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
    {
        public DbSet<OfertaRegistro> Ofertas => Set<OfertaRegistro>();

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
        }
    }
}
