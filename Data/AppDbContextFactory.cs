using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace My_Webhook.Data
{
    // Lo usa solo la herramienta "dotnet ef" para generar migraciones.
    // No arranca el Worker ni usa Program.cs, y no se conecta a la base al generar.
    public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext(string[] args)
        {
            var opciones = new DbContextOptionsBuilder<AppDbContext>()
                .UseSqlServer("Server=(localdb)\\MSSQLLocalDB;Database=BuscadorEmpleo;Trusted_Connection=True;TrustServerCertificate=True;")
                .Options;

            return new AppDbContext(opciones);
        }
    }
}
