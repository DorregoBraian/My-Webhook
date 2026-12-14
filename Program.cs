using Microsoft.EntityFrameworkCore;
using My_Webhook;
using My_Webhook.Data;
using My_Webhook.DTOs;
using My_Webhook.IServices;
using My_Webhook.Services;
using Serilog;

var builder = Host.CreateApplicationBuilder(args);

// Logs de Serilog: consola + archivo diario en la carpeta logs\ del proyecto (ignorada por Git)
var logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File(
        Path.Combine(builder.Environment.ContentRootPath, "logs", "buscador-.log"),
        rollingInterval: RollingInterval.Day)
    .CreateLogger();

builder.Logging.ClearProviders();
builder.Logging.AddSerilog(logger, dispose: true);

// Base de datos: SQL Server por defecto. PostgreSQL queda como respaldo cambiando Database:Proveedor.
var proveedor = builder.Configuration["Database:Proveedor"] ?? "SqlServer";
builder.Services.AddDbContextFactory<AppDbContext>(opciones =>
{
    if (proveedor.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        opciones.UseNpgsql(builder.Configuration.GetConnectionString("PostgreSQLConnection"));
    else
        opciones.UseSqlServer(builder.Configuration.GetConnectionString("SQLServerConnection"));
});

builder.Services.Configure<GmailOptions>(builder.Configuration.GetSection("Gmail"));
builder.Services.AddSingleton<IAlertasGmail, GmailAlertasService>();
builder.Services.AddSingleton<IOfertasRepositorio, OfertasRepositorio>();

builder.Services.AddHostedService<Worker>();

var host = builder.Build();

// Crea la base de datos y la tabla Ofertas si no existen
var fabrica = host.Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
await using (var db = await fabrica.CreateDbContextAsync())
{
    await db.Database.EnsureCreatedAsync();
}

host.Run();
