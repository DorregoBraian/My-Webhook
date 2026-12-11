using My_Webhook;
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

builder.Services.Configure<GmailOptions>(builder.Configuration.GetSection("Gmail"));
builder.Services.AddSingleton<IAlertasGmail, GmailAlertasService>();

builder.Services.AddHostedService<Worker>();

var host = builder.Build();
host.Run();
