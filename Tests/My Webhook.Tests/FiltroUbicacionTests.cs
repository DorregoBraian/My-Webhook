using My_Webhook.DTOs;
using My_Webhook.IServices;
using My_Webhook.Services;

namespace My_Webhook.Tests;

public class FiltroUbicacionTests
{
    private const string TextoEspanol =
        "Buscamos un desarrollador para trabajar con el equipo de la empresa y la plataforma.";
    private const string TextoIngles =
        "We are looking for a developer. You will work with our team and the stack is great.";

    private readonly IFiltroUbicacion _filtro;

    public FiltroUbicacionTests()
    {
        // Arrange
        var opciones = new UbicacionOptions
        {
            Latitud = -34.771211,
            Longitud = -58.244316,
            RadioKmPresencialOHibrido = 35,
            PaisesHispanohablantes = ["AR", "MX", "CL", "ES", "CO"],
        };
        var localidades = FiltroUbicacion.CargarLocalidades(RutaLocalidades());
        _filtro = new FiltroUbicacion(opciones, localidades);
    }

    [Fact]
    public void Evaluar_RemotaEnEspanol_DevuelveAceptada()
    {
        // Arrange
        var oferta = CrearOferta("fully_remote", pais: "Remoto");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Aceptada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_RemotaEnInglesDesdePaisNoHispanohablante_DevuelveDescartada()
    {
        // Arrange
        var oferta = CrearOferta("fully_remote", pais: "Estados Unidos", descripcion: TextoIngles);

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Descartada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_RemotaEnInglesSinPais_DevuelveRevisar()
    {
        // Arrange
        var oferta = CrearOferta("fully_remote", pais: "Remoto", descripcion: TextoIngles);

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Revisar, resultado.Estado);
    }

    [Fact]
    public void Evaluar_RemotaEnInglesDesdeMexico_DevuelveAceptada()
    {
        // Arrange
        var oferta = CrearOferta("fully_remote", pais: "Remoto, México", descripcion: TextoIngles);

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Aceptada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_PresencialEnBerazategui_DevuelveAceptada()
    {
        // Arrange
        var oferta = CrearOferta("no_remote", ciudades: "Berazategui (Argentina)");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Aceptada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_PresencialEnLaPlataDentroDelRadio_DevuelveAceptada()
    {
        // Arrange
        var oferta = CrearOferta("no_remote", ciudades: "La Plata (Argentina)");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Aceptada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_PresencialEnCaba_DevuelveAceptada()
    {
        // Arrange
        var oferta = CrearOferta("no_remote", ciudades: "Buenos Aires (Argentina)");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Aceptada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_PresencialEnMarDelPlata_DevuelveDescartada()
    {
        // Arrange
        var oferta = CrearOferta("no_remote", ciudades: "Mar del Plata (Argentina)");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Descartada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_HibridaEnMarDelPlata_DevuelveAceptada()
    {
        // Arrange
        var oferta = CrearOferta("hybrid", ciudades: "Mar del Plata (Argentina)");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Aceptada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_PresencialEnCordoba_DevuelveDescartada()
    {
        // Arrange
        var oferta = CrearOferta("no_remote", ciudades: "Córdoba (Argentina)");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Descartada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_HibridaEnCordoba_DevuelveDescartada()
    {
        // Arrange
        var oferta = CrearOferta("hybrid", ciudades: "Córdoba (Argentina)");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Descartada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_PresencialEnChile_DevuelveDescartada()
    {
        // Arrange
        var oferta = CrearOferta("no_remote", ciudades: "Santiago (Chile)");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Descartada, resultado.Estado);
    }

    [Fact]
    public void Evaluar_PresencialEnArgentinaSinCiudad_DevuelveRevisar()
    {
        // Arrange
        var oferta = CrearOferta("no_remote", pais: "Argentina");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Revisar, resultado.Estado);
    }

    [Fact]
    public void Evaluar_PresencialEnCiudadArgentinaDesconocida_DevuelveRevisar()
    {
        // Arrange
        var oferta = CrearOferta("no_remote", ciudades: "Ciudad Imaginaria (Argentina)");

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Revisar, resultado.Estado);
    }

    [Fact]
    public void Evaluar_OfertaDeGmailSinModalidad_DevuelveRevisar()
    {
        // Arrange
        var oferta = CrearOferta(null);

        // Act
        var resultado = _filtro.Evaluar(oferta);

        // Assert
        Assert.Equal(EstadoUbicacion.Revisar, resultado.Estado);
    }

    [Fact]
    public void DistanciaKm_BerazateguiACaba_DevuelveDistanciaEsperada()
    {
        // Arrange
        const double latitudOrigen = -34.771211;
        const double longitudOrigen = -58.244316;
        const double latitudDestino = -34.6037;
        const double longitudDestino = -58.3816;

        // Act
        var distancia = FiltroUbicacion.DistanciaKm(
            latitudOrigen,
            longitudOrigen,
            latitudDestino,
            longitudDestino);

        // Assert
        Assert.InRange(distancia, 20, 30);
    }

    private static string RutaLocalidades()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null)
        {
            var candidata = Path.Combine(carpeta.FullName, "Datos", "localidades.json");
            if (File.Exists(candidata))
                return candidata;

            carpeta = carpeta.Parent;
        }

        throw new FileNotFoundException("No se encontró Datos/localidades.json");
    }

    private static OfertaEncontrada CrearOferta(
        string? modalidad,
        string? ciudades = null,
        string? pais = null,
        string? descripcion = TextoEspanol)
        => new(
            "https://ejemplo.com/oferta",
            "GetOnBoard",
            "Desarrollador",
            DateTimeOffset.UtcNow,
            Titulo: "Desarrollador",
            Descripcion: descripcion,
            Pais: pais,
            Ciudades: ciudades,
            ModalidadRemota: modalidad);
}
