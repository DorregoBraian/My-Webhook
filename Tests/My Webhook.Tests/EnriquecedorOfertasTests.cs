using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using My_Webhook.DTOs;
using My_Webhook.IServices;
using My_Webhook.Services;
using Xunit;

namespace My_Webhook.Tests
{
    public class EnriquecedorOfertasTests
    {
        private const string PaginaConDatos = """
            <script type="application/ld+json">
            { "@type": "JobPosting", "title": "Dev .NET", "description": "<p>Trabajo remoto</p>",
              "employmentType": "FULL_TIME", "jobLocationType": "TELECOMMUTE",
              "jobLocation": { "address": { "addressLocality": "Quilmes", "addressCountry": "AR" } } }
            </script>
            """;

        // Lector falso: devuelve HTML por URL y cuenta cuántas páginas se pidieron
        private class LectorFalso(Dictionary<string, string?> paginas) : ILectorPaginas
        {
            public List<string> Pedidas { get; } = [];

            public Task<string?> ObtenerHtmlAsync(string url, CancellationToken ct)
            {
                Pedidas.Add(url);
                return Task.FromResult(paginas.GetValueOrDefault(url));
            }
        }

        private static OfertaEncontrada Gmail(string url) =>
            new(url, "LinkedIn", "Asunto original", DateTimeOffset.Now);

        private static OfertaEncontrada GetOnBoard(string url) =>
            new(url, "GetOnBoard", "Asunto GoB", DateTimeOffset.Now, Titulo: "Titulo GoB");

        private static EnriquecedorOfertas Crear(ILectorPaginas lector, LecturaOptions? opciones = null) =>
            new(lector, Options.Create(opciones ?? new LecturaOptions { PausaSegundos = 0 }),
                NullLogger<EnriquecedorOfertas>.Instance);

        [Fact]
        public async Task CompletaLaOfertaDeGmailConLosDatosDeLaPagina()
        {
            var lector = new LectorFalso(new() { ["https://x/1"] = PaginaConDatos });

            var resultado = await Crear(lector).EnriquecerAsync([Gmail("https://x/1")], default);

            var oferta = Assert.Single(resultado);
            Assert.Equal("Dev .NET", oferta.Titulo);
            Assert.Equal("Trabajo remoto", oferta.Descripcion);
            Assert.Equal("Quilmes (AR)", oferta.Ciudades);
            Assert.Equal("Full time", oferta.Modalidad);
            Assert.Equal("fully_remote", oferta.ModalidadRemota);
            Assert.Equal("Asunto original", oferta.Asunto);
        }

        [Fact]
        public async Task NoLeeLasOfertasDeGetOnBoard()
        {
            var lector = new LectorFalso(new() { ["https://x/gob"] = PaginaConDatos });

            var resultado = await Crear(lector).EnriquecerAsync([GetOnBoard("https://x/gob")], default);

            Assert.Empty(lector.Pedidas);
            Assert.Equal("Titulo GoB", Assert.Single(resultado).Titulo);
        }

        [Fact]
        public async Task RespetaElMaximoDePaginasPorCiclo()
        {
            var lector = new LectorFalso(new());
            var opciones = new LecturaOptions { PausaSegundos = 0, MaxPaginasPorCiclo = 2 };

            var resultado = await Crear(lector, opciones).EnriquecerAsync(
                [Gmail("https://x/1"), Gmail("https://x/2"), Gmail("https://x/3")], default);

            Assert.Equal(2, lector.Pedidas.Count);
            Assert.Equal(3, resultado.Count); // la tercera se devuelve igual, sin datos extra
        }

        [Fact]
        public async Task SiLaPaginaFallaLaOfertaQuedaComoEstaba()
        {
            var lector = new LectorFalso(new() { ["https://x/1"] = null });
            var original = Gmail("https://x/1");

            var resultado = await Crear(lector).EnriquecerAsync([original], default);

            Assert.Equal(original, Assert.Single(resultado));
        }

        [Fact]
        public async Task SiEstaDeshabilitadaNoAbreNada()
        {
            var lector = new LectorFalso(new() { ["https://x/1"] = PaginaConDatos });
            var opciones = new LecturaOptions { Habilitada = false };

            var resultado = await Crear(lector, opciones).EnriquecerAsync([Gmail("https://x/1")], default);

            Assert.Empty(lector.Pedidas);
            Assert.Null(Assert.Single(resultado).Ciudades);
        }
    }
}
