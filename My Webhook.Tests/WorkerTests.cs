using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using My_Webhook.DTOs;
using My_Webhook.IServices;
using My_Webhook.Services;

namespace My_Webhook.Tests;

public class WorkerTests
{
    private readonly Mock<IFuenteOfertas> _fuenteMock;
    private readonly Worker _sut;

    public WorkerTests()
    {
        _fuenteMock = new Mock<IFuenteOfertas>();
        _fuenteMock
            .Setup(fuente => fuente.ObtenerOfertasAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Ciclo:HoraEjecucion"] = "hora-invalida",
                ["Ciclo:EjecutarAlIniciar"] = "true",
            })
            .Build();

        _sut = CrearWorker(configuracion);
    }

    [Fact]
    public async Task StartAsync_HoraInvalida_FinalizaSinEjecutarElCiclo()
    {
        // Arrange
        using var cancellation = new CancellationTokenSource();

        // Act
        await _sut.StartAsync(cancellation.Token);
        await _sut.StopAsync(CancellationToken.None);

        // Assert
        _fuenteMock.Verify(
            fuente => fuente.ObtenerOfertasAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    private Worker CrearWorker(IConfiguration configuracion)
    {
        var lectorMock = new Mock<ILectorPaginas>();
        var enriquecedor = new EnriquecedorOfertas(
            lectorMock.Object,
            Options.Create(new LecturaOptions { PausaSegundos = 0 }),
            NullLogger<EnriquecedorOfertas>.Instance);
        var repositorioMock = new Mock<IOfertasRepositorio>();
        var puntuadorMock = new Mock<IAiPuntuador>();
        var filtroMock = new Mock<IFiltroUbicacion>();
        var telegram = new TelegramCliente(
            Options.Create(new TelegramOptions()),
            NullLogger<TelegramCliente>.Instance);

        return new Worker(
            NullLogger<Worker>.Instance,
            configuracion,
            [_fuenteMock.Object],
            repositorioMock.Object,
            enriquecedor,
            telegram,
            puntuadorMock.Object,
            filtroMock.Object);
    }
}
