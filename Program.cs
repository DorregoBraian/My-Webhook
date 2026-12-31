using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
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
builder.Services.Configure<GetOnBoardOptions>(builder.Configuration.GetSection("GetOnBoard"));

// Fuentes de ofertas: Gmail (alertas) y Get on Board (API pública, sin clave)
builder.Services.AddSingleton<IAlertasGmail, GmailAlertasService>();
builder.Services.AddSingleton<IFuenteOfertas>(sp => sp.GetRequiredService<IAlertasGmail>());
builder.Services.AddSingleton(sp => new HttpClient
{
    BaseAddress = new Uri(sp.GetRequiredService<IOptions<GetOnBoardOptions>>().Value.BaseUrl)
});
builder.Services.AddSingleton<IFuenteOfertas, GetOnBoardFuente>();

// Filtro de ubicación y modalidad (sección Ubicacion + Datos/localidades.json)
builder.Services.Configure<UbicacionOptions>(builder.Configuration.GetSection("Ubicacion"));
builder.Services.AddSingleton<IFiltroUbicacion>(sp => new FiltroUbicacion(
    sp.GetRequiredService<IOptions<UbicacionOptions>>().Value,
    FiltroUbicacion.CargarLocalidades(Path.Combine(builder.Environment.ContentRootPath, "Datos", "localidades.json"))));

builder.Services.AddSingleton<IOfertasRepositorio, OfertasRepositorio>();

// Telegram: avisos de ofertas y botones "Me interesa" / "Descartar"
builder.Services.Configure<TelegramOptions>(builder.Configuration.GetSection("Telegram"));
builder.Services.AddSingleton<TelegramCliente>();

// Puntuación IA local: CV en PDF + Ollama en la propia PC (los datos no salen del equipo)
builder.Services.Configure<IaOptions>(builder.Configuration.GetSection("IA"));
builder.Services.AddSingleton<CurriculumProvider>();
builder.Services.AddSingleton<IAiPuntuador>(sp =>
{
    var ia = sp.GetRequiredService<IOptions<IaOptions>>().Value;
    var http = new HttpClient
    {
        BaseAddress = new Uri(ia.OllamaBaseUrl),
        Timeout = TimeSpan.FromSeconds(ia.TimeoutSegundos),
    };
    return new OllamaPuntuador(http, sp.GetRequiredService<IOptions<IaOptions>>(),
        sp.GetRequiredService<CurriculumProvider>(),
        sp.GetRequiredService<ILogger<OllamaPuntuador>>());
});

// Lectura de las páginas de las ofertas de Gmail (datos de ciudad, modalidad, descripción)
builder.Services.Configure<LecturaOptions>(builder.Configuration.GetSection("Lectura"));
builder.Services.AddSingleton<ILectorPaginas, LectorPaginas>();
builder.Services.AddSingleton<EnriquecedorOfertas>();

// Postulación: Playwright abre la oferta y saca una captura (nunca se postula solo)
builder.Services.Configure<PostulacionOptions>(builder.Configuration.GetSection("Postulacion"));
builder.Services.AddSingleton<PostulacionService>();
builder.Services.AddHostedService<TelegramBotService>();

builder.Services.AddHostedService<Worker>();

var host = builder.Build();

// Aplica al arrancar las migraciones pendientes (crea o actualiza tablas sin borrar datos).
// PostgreSQL no tiene migraciones en este proyecto: se omite para no aplicar scripts de SQL Server.
var registrador = host.Services.GetRequiredService<ILogger<Program>>();
if (proveedor.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
{
    registrador.LogWarning("Proveedor PostgreSQL: las migraciones no se aplican automáticamente.");
}
else
{
    var fabrica = host.Services.GetRequiredService<IDbContextFactory<AppDbContext>>();
    await using var db = await fabrica.CreateDbContextAsync();
    await db.Database.MigrateAsync();
    registrador.LogInformation("Migraciones de SQL Server aplicadas.");
}

host.Run();
