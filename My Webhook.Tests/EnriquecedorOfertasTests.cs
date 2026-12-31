using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using My_Webhook.DTOs;
using My_Webhook.IServices;
using My_Webhook.Services;

namespace My_Webhook.Tests;

public class EnriquecedorOfertasTests
{
    private const string PaginaConDatos = """
        <script type="application/ld+json">
        { "@type": "JobPosting", "title": "Dev .NET", "description": "<p>Trabajo remoto</p>",
          "employmentType": "FULL_TIME", "jobLocationType": "TELECOMMUTE",
          "jobLocation": { "address": { "addressLocality": "Quilmes", "addressCountry": "AR" } } }
        </script>
        """;

    private readonly Mock<ILectorPaginas> _lectorMock;
    private readonly EnriquecedorOfertas _sut;

    public EnriquecedorOfertasTests()
    {
        _lectorMock = new Mock<ILectorPaginas>();
        _sut = CrearSut(new LecturaOptions { PausaSegundos = 0 });
    }

    [Fact]
    public async Task EnriquecerAsync_OfertaDeGmailConPaginaValida_CombinaLosDatos()
    {
        // Arrange
        var oferta = CrearGmail("https://x/1");
        _lectorMock
            .Setup(lector => lector.ObtenerHtmlAsync(oferta.Url, It.IsAny<CancellationToken>()))
            .ReturnsAsync(PaginaConDatos);

        // Act
        var resultado = await _sut.EnriquecerAsync([oferta], CancellationToken.None);

        // Assert
        var enriquecida = Assert.Single(resultado);
        Assert.Equal("Dev .NET", enriquecida.Titulo);
        Assert.Equal("Trabajo remoto", enriquecida.Descripcion);
        Assert.Equal("Quilmes (AR)", enriquecida.Ciudades);
        Assert.Equal("Full time", enriquecida.Modalidad);
        Assert.Equal("fully_remote", enriquecida.ModalidadRemota);
        Assert.Equal("Asunto original", enriquecida.Asunto);
        _lectorMock.Verify(
            lector => lector.ObtenerHtmlAsync(oferta.Url, It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task EnriquecerAsync_OfertaDeGetOnBoard_NoLeeLaPagina()
    {
        // Arrange
        var oferta = CrearGetOnBoard("https://x/gob");

        // Act
        var resultado = await _sut.EnriquecerAsync([oferta], CancellationToken.None);

        // Assert
        Assert.Equal("Titulo GoB", Assert.Single(resultado).Titulo);
        _lectorMock.Verify(
            lector => lector.ObtenerHtmlAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task EnriquecerAsync_ExcedeMaximoDePaginas_ConservaLasOfertasRestantes()
    {
        // Arrange
        var ofertas = new[]
        {
            CrearGmail("https://x/1"),
            CrearGmail("https://x/2"),
            CrearGmail("https://x/3"),
        };
        _lectorMock
            .Setup(lector => lector.ObtenerHtmlAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);
        var sut = CrearSut(new LecturaOptions { PausaSegundos = 0, MaxPaginasPorCiclo = 2 });

        // Act
        var resultado = await sut.EnriquecerAsync(ofertas, CancellationToken.None);

        // Assert
        Assert.Equal(3, resultado.Count);
        Assert.Equal(ofertas[2], resultado[2]);
        _lectorMock.Verify(
            lector => lector.ObtenerHtmlAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2));
    }

    [Fact]
    public async Task EnriquecerAsync_PaginaNoDisponible_ConservaLaOfertaOriginal()
    {
        // Arrange
        var oferta = CrearGmail("https://x/1");
        _lectorMock
            .Setup(lector => lector.ObtenerHtmlAsync(oferta.Url, It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);

        // Act
        var resultado = await _sut.EnriquecerAsync([oferta], CancellationToken.None);

        // Assert
        Assert.Equal(oferta, Assert.Single(resultado));
    }

    [Fact]
    public async Task EnriquecerAsync_LecturaDeshabilitada_NoSolicitaPaginas()
    {
        // Arrange
        var oferta = CrearGmail("https://x/1");
        var sut = CrearSut(new LecturaOptions { Habilitada = false });

        // Act
        var resultado = await sut.EnriquecerAsync([oferta], CancellationToken.None);

        // Assert
        Assert.Equal(oferta, Assert.Single(resultado));
        _lectorMock.Verify(
            lector => lector.ObtenerHtmlAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private EnriquecedorOfertas CrearSut(LecturaOptions opciones)
        => new(
            _lectorMock.Object,
            Options.Create(opciones),
            NullLogger<EnriquecedorOfertas>.Instance);

    private static OfertaEncontrada CrearGmail(string url)
        => new(url, "LinkedIn", "Asunto original", DateTimeOffset.UtcNow);

    private static OfertaEncontrada CrearGetOnBoard(string url)
        => new(url, "GetOnBoard", "Asunto GoB", DateTimeOffset.UtcNow, Titulo: "Titulo GoB");
}
