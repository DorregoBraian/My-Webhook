using System.Net;
using System.Net.Http;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using My_Webhook.DTOs;
using My_Webhook.IServices;
using My_Webhook.Services;

namespace My_Webhook.Tests
{
    public class OllamaPuntuadorTests
    {
        [Fact]
        public async Task PuntuarAsync_RespuestaJsonValida_RetornaResultadoCorrecto()
        {
            // Arrange
            var handler = new CapturingHandler(_ => RespuestaOllama(85, "Buen encaje", ["C#", "SQL"], ["Angular"]));
            var opciones = CrearOpciones();
            using var http = CrearHttpClient(handler);
            var sut = CrearSut(http, opciones);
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
            Assert.NotEqual(default, resultado.Fecha);
        }

        [Theory]
        [InlineData(150, 100)]
        [InlineData(0, 1)]
        public async Task PuntuarAsync_PuntuacionFueraDeRango_SeAjustaAlLimite(int recibida, int esperada)
        {
            // Arrange
            var handler = new CapturingHandler(_ => RespuestaOllama(recibida, "Resumen", [], []));
            using var http = CrearHttpClient(handler);
            var sut = CrearSut(http, CrearOpciones());

            // Act
            var resultado = await sut.PuntuarAsync(CrearOferta(), TipoCv.Ats, CancellationToken.None);

            // Assert
            Assert.NotNull(resultado);
            Assert.Equal(esperada, resultado.Puntuacion);
        }

        [Fact]
        public async Task PuntuarAsync_JSONMalFormado_RetornaNullSinLanzar()
        {
            // Arrange
            var handler = new CapturingHandler(_ => RespuestaOllamaConContenido("texto no es JSON válido"));
            using var http = CrearHttpClient(handler);
            var sut = CrearSut(http, CrearOpciones());

            // Act
            var resultado = await sut.PuntuarAsync(CrearOferta(), TipoCv.Ats, CancellationToken.None);

            // Assert
            Assert.Null(resultado);
            Assert.Equal(2, handler.Llamadas);
        }

        [Fact]
        public async Task PuntuarAsync_OllamaCaido_RetornaNullSinLanzar()
        {
            // Arrange
            var handler = new CapturingHandler(_ => throw new HttpRequestException("Ollama no está disponible"));
            using var http = CrearHttpClient(handler);
            var sut = CrearSut(http, CrearOpciones());

            // Act
            var resultado = await sut.PuntuarAsync(CrearOferta(), TipoCv.Ats, CancellationToken.None);

            // Assert
            Assert.Null(resultado);
            Assert.Equal(2, handler.Llamadas);
        }

        [Fact]
        public async Task PuntuarAsync_IADeshabilitada_NoLlamaOllamaYRetornaNull()
        {
            // Arrange
            var handler = new CapturingHandler(_ => RespuestaOllama(80, "No debe llamarse", [], []));
            using var http = CrearHttpClient(handler);
            var opciones = CrearOpciones();
            opciones.Value.Habilitada = false;
            var sut = CrearSut(http, opciones);

            // Act
            var resultado = await sut.PuntuarAsync(CrearOferta(), TipoCv.Ats, CancellationToken.None);

            // Assert
            Assert.Null(resultado);
            Assert.Equal(0, handler.Llamadas);
        }

        [Fact]
        public async Task PuntuarAsync_OfertaValida_EnvíaRequestEstructuradoConCvYSinUrl()
        {
            // Arrange
            var handler = new CapturingHandler(_ => RespuestaOllama(75, "Encaje medio", ["C#"], ["Angular"]));
            using var http = CrearHttpClient(handler);
            var sut = CrearSut(http, CrearOpciones());
            var oferta = CrearOferta();

            // Act
            var resultado = await sut.PuntuarAsync(oferta, TipoCv.Ats, CancellationToken.None);

            // Assert
            Assert.NotNull(resultado);
            Assert.NotNull(handler.Contenido);
            using var request = JsonDocument.Parse(handler.Contenido);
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

        private static OllamaPuntuador CrearSut(HttpClient http, IOptions<IaOptions> opciones)
            => new(http, opciones, new CurriculumFalso(), NullLogger<OllamaPuntuador>.Instance);

        private static HttpClient CrearHttpClient(CapturingHandler handler)
            => new(handler) { BaseAddress = new Uri("http://127.0.0.1:11434/") };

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

        private static HttpResponseMessage RespuestaOllama(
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
            return RespuestaOllamaConContenido(contenido);
        }

        private static HttpResponseMessage RespuestaOllamaConContenido(string contenido)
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

        private sealed class CurriculumFalso : ICurriculumProvider
        {
            public string ObtenerTexto(TipoCv tipo) => "Texto profesional del CV";
        }

        private sealed class CapturingHandler(
            Func<HttpRequestMessage, HttpResponseMessage> respuesta) : HttpMessageHandler
        {
            public int Llamadas { get; private set; }
            public string? Contenido { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request, CancellationToken cancellationToken)
            {
                Llamadas++;
                Contenido = request.Content is null
                    ? null
                    : await request.Content.ReadAsStringAsync(cancellationToken);
                return respuesta(request);
            }
        }
    }
}
