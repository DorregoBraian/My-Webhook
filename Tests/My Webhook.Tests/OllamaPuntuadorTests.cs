using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Moq.Protected;
using My_Webhook.DTOs;
using My_Webhook.IServices;
using My_Webhook.Services;

namespace My_Webhook.Tests;

public class OllamaPuntuadorTests
{
    private readonly Mock<ICurriculumProvider> _curriculumMock;

    public OllamaPuntuadorTests()
    {
        _curriculumMock = new Mock<ICurriculumProvider>();
        _curriculumMock
            .Setup(curriculum => curriculum.ObtenerTexto(It.IsAny<TipoCv>()))
            .Returns("Texto profesional del CV");
    }

    [Fact]
    public async Task PuntuarAsync_RespuestaJsonValida_DevuelveResultadoCorrecto()
    {
        // Arrange
        var captura = new HttpCaptura(_ => CrearRespuestaOllama(
            85,
            "Buen encaje",
            ["C#", "SQL"],
            ["Angular"]));
        using var http = captura.CrearCliente();
        var sut = CrearSut(http, CrearOpciones());
        var oferta = CrearOferta();

        // Act
        var resultado = await sut.PuntuarAsync(oferta, TipoCv.Ats, CancellationToken.None);

        // Assert
        Assert.NotNull(resultado);
        Assert.Equal(85, resultado.Puntuacion);
        Assert.Equal("Buen encaje", resultado.Resumen);
        Assert.Contains("C#", resultado.Fortalezas);
        Assert.Contains("Angular", resultado.Brechas);
        Assert.Equal("qwen3.5:9b", resultado.Modelo);
        Assert.Equal("cv-test", resultado.VersionCv);
        Assert.Equal("ATS", resultado.FuenteCv);
        Assert.NotEqual(default(DateTimeOffset), resultado.Fecha);
    }

    [Theory]
    [InlineData(150, 100)]
    [InlineData(0, 1)]
    public async Task PuntuarAsync_PuntuacionFueraDeRango_RecortaAlLimite(int recibida, int esperada)
    {
        // Arrange
        var captura = new HttpCaptura(_ => CrearRespuestaOllama(recibida, "Resumen", [], []));
        using var http = captura.CrearCliente();
        var sut = CrearSut(http, CrearOpciones());

        // Act
        var resultado = await sut.PuntuarAsync(CrearOferta(), TipoCv.Ats, CancellationToken.None);

        // Assert
        Assert.NotNull(resultado);
        Assert.Equal(esperada, resultado.Puntuacion);
    }

    [Fact]
    public async Task PuntuarAsync_RespuestaJsonMalFormada_DevuelveNullTrasReintentar()
    {
        // Arrange
        var captura = new HttpCaptura(_ => CrearRespuestaOllamaConContenido("texto no es JSON válido"));
        using var http = captura.CrearCliente();
        var sut = CrearSut(http, CrearOpciones());

        // Act
        var resultado = await sut.PuntuarAsync(CrearOferta(), TipoCv.Ats, CancellationToken.None);

        // Assert
        Assert.Null(resultado);
        Assert.Equal(2, captura.Llamadas);
    }

    [Fact]
    public async Task PuntuarAsync_OllamaNoDisponible_DevuelveNullTrasReintentar()
    {
        // Arrange
        var captura = new HttpCaptura(_ => throw new HttpRequestException("Ollama no está disponible"));
        using var http = captura.CrearCliente();
        var sut = CrearSut(http, CrearOpciones());

        // Act
        var resultado = await sut.PuntuarAsync(CrearOferta(), TipoCv.Ats, CancellationToken.None);

        // Assert
        Assert.Null(resultado);
        Assert.Equal(2, captura.Llamadas);
    }

    [Fact]
    public async Task PuntuarAsync_IaDeshabilitada_NoLlamaOllama()
    {
        // Arrange
        var captura = new HttpCaptura(_ => CrearRespuestaOllama(80, "No debe llamarse", [], []));
        using var http = captura.CrearCliente();
        var opciones = CrearOpciones();
        opciones.Value.Habilitada = false;
        var sut = CrearSut(http, opciones);

        // Act
        var resultado = await sut.PuntuarAsync(CrearOferta(), TipoCv.Ats, CancellationToken.None);

        // Assert
        Assert.Null(resultado);
        Assert.Equal(0, captura.Llamadas);
    }

    [Fact]
    public async Task PuntuarAsync_OfertaValida_EnvíaRequestConCvYSinUrl()
    {
        // Arrange
        var captura = new HttpCaptura(_ => CrearRespuestaOllama(
            75,
            "Encaje medio",
            ["C#"],
            ["Angular"]));
        using var http = captura.CrearCliente();
        var sut = CrearSut(http, CrearOpciones());
        var oferta = CrearOferta();

        // Act
        var resultado = await sut.PuntuarAsync(oferta, TipoCv.Ats, CancellationToken.None);

        // Assert
        Assert.NotNull(resultado);
        Assert.NotNull(captura.Contenido);
        using var request = JsonDocument.Parse(captura.Contenido);
        var root = request.RootElement;
        Assert.Equal("qwen3.5:9b", root.GetProperty("model").GetString());
        Assert.False(root.GetProperty("stream").GetBoolean());
        Assert.False(root.GetProperty("think").GetBoolean());
        Assert.Equal(JsonValueKind.Object, root.GetProperty("format").ValueKind);
        var prompt = root.GetProperty("messages")[1].GetProperty("content").GetString();
        Assert.Contains("Texto profesional del CV", prompt);
        Assert.Contains("Desarrollador .NET Senior", prompt);
        Assert.DoesNotContain(oferta.Url, prompt);
    }

    private OllamaPuntuador CrearSut(HttpClient http, IOptions<IaOptions> opciones)
        => new(
            http,
            opciones,
            _curriculumMock.Object,
            NullLogger<OllamaPuntuador>.Instance);

    private static IOptions<IaOptions> CrearOpciones()
        => Options.Create(new IaOptions
        {
            Habilitada = true,
            Modelo = "qwen3.5:9b",
            OllamaBaseUrl = "http://127.0.0.1:11434/",
            TimeoutSegundos = 10,
            Temperatura = 0,
            MantenerModelo = "10m",
            Reintentos = 1,
            VersionCv = "cv-test",
            MaxCaracteresCv = 8000,
            MaxCaracteresOferta = 6000,
        });

    private static OfertaEncontrada CrearOferta()
        => new(
            Url: "https://ejemplo.com/oferta-privada",
            Plataforma: "LinkedIn",
            Asunto: "Desarrollador .NET",
            Fecha: DateTimeOffset.UtcNow,
            Titulo: "Desarrollador .NET Senior",
            Descripcion: "Buscamos desarrollador .NET con experiencia en APIs.",
            Categoria: "IT",
            Seniority: "Senior",
            Empresa: "Acme");

    private static HttpResponseMessage CrearRespuestaOllama(
        int puntuacion,
        string resumen,
        IReadOnlyList<string> fortalezas,
        IReadOnlyList<string> brechas)
    {
        var contenido = JsonSerializer.Serialize(new
        {
            puntuacion,
            resumen,
            fortalezas,
            brechas,
        });
        return CrearRespuestaOllamaConContenido(contenido);
    }

    private static HttpResponseMessage CrearRespuestaOllamaConContenido(string contenido)
    {
        var cuerpo = JsonSerializer.Serialize(new
        {
            message = new
            {
                role = "assistant",
                content = contenido,
            },
        });
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(cuerpo),
        };
    }

    private sealed class HttpCaptura
    {
        private readonly Mock<HttpMessageHandler> _handler = new();

        public int Llamadas { get; private set; }
        public string? Contenido { get; private set; }

        public HttpCaptura(Func<HttpRequestMessage, HttpResponseMessage> respuesta)
        {
            _handler
                .Protected()
                .Setup<Task<HttpResponseMessage>>(
                    "SendAsync",
                    ItExpr.IsAny<HttpRequestMessage>(),
                    ItExpr.IsAny<CancellationToken>())
                .Returns(async (HttpRequestMessage request, CancellationToken ct) =>
                {
                    Llamadas++;
                    Contenido = request.Content is null
                        ? null
                        : await request.Content.ReadAsStringAsync(ct);
                    return respuesta(request);
                });
        }

        public HttpClient CrearCliente()
            => new(_handler.Object)
            {
                BaseAddress = new Uri("http://127.0.0.1:11434/"),
            };
    }
}
