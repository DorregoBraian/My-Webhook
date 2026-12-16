using My_Webhook.DTOs;
using My_Webhook.IServices;
using My_Webhook.Services;
using Xunit;

namespace My_Webhook.Tests
{
    public class FiltroUbicacionTests
    {
        private const string TextoEspanol = "Buscamos un desarrollador para trabajar con el equipo de la empresa y la plataforma.";
        private const string TextoIngles = "We are looking for a developer. You will work with our team and the stack is great.";

        private static readonly UbicacionOptions Opciones = new()
        {
            Latitud = -34.771211,
            Longitud = -58.244316,
            RadioKmPresencialOHibrido = 35,
            PaisesHispanohablantes = ["AR", "MX", "CL", "ES", "CO"],
        };

        private static readonly IFiltroUbicacion Filtro = new FiltroUbicacion(
            Opciones,
            FiltroUbicacion.CargarLocalidades(RutaLocalidades()));

        private static string RutaLocalidades()
        {
            // Sube desde la carpeta de pruebas hasta encontrar Datos/localidades.json del proyecto principal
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

        private static OfertaEncontrada Oferta(
            string? modalidad,
            string? ciudades = null,
            string? pais = null,
            string? descripcion = TextoEspanol) =>
            new("https://ejemplo.com/oferta", "GetOnBoard", "Desarrollador", DateTimeOffset.Now,
                Titulo: "Desarrollador",
                Descripcion: descripcion,
                Pais: pais,
                Ciudades: ciudades,
                ModalidadRemota: modalidad);

        // ---- Remoto ----

        [Fact]
        public void Remota_en_espanol_se_acepta()
        {
            var r = Filtro.Evaluar(Oferta("fully_remote", pais: "Remoto"));
            Assert.Equal(EstadoUbicacion.Aceptada, r.Estado);
        }

        [Fact]
        public void Remota_en_ingles_desde_pais_no_hispanohablante_se_descarta()
        {
            var r = Filtro.Evaluar(Oferta("fully_remote", pais: "Estados Unidos", descripcion: TextoIngles));
            Assert.Equal(EstadoUbicacion.Descartada, r.Estado);
        }

        [Fact]
        public void Remota_en_ingles_sin_pais_queda_para_revisar()
        {
            var r = Filtro.Evaluar(Oferta("fully_remote", pais: "Remoto", descripcion: TextoIngles));
            Assert.Equal(EstadoUbicacion.Revisar, r.Estado);
        }

        [Fact]
        public void Remota_en_ingles_desde_mexico_se_acepta()
        {
            var r = Filtro.Evaluar(Oferta("fully_remote", pais: "Remoto, México", descripcion: TextoIngles));
            Assert.Equal(EstadoUbicacion.Aceptada, r.Estado);
        }

        // ---- Presencial e híbrido en Buenos Aires ----

        [Fact]
        public void Presencial_en_Berazategui_se_acepta()
        {
            var r = Filtro.Evaluar(Oferta("no_remote", ciudades: "Berazategui (Argentina)"));
            Assert.Equal(EstadoUbicacion.Aceptada, r.Estado);
        }

        [Fact]
        public void Presencial_en_La_Plata_a_menos_de_35_km_se_acepta()
        {
            var r = Filtro.Evaluar(Oferta("no_remote", ciudades: "La Plata (Argentina)"));
            Assert.Equal(EstadoUbicacion.Aceptada, r.Estado);
        }

        [Fact]
        public void Presencial_en_CABA_por_su_nombre_de_ciudad_se_acepta()
        {
            // Get on Board llama "Buenos Aires" a la ciudad autónoma
            var r = Filtro.Evaluar(Oferta("no_remote", ciudades: "Buenos Aires (Argentina)"));
            Assert.Equal(EstadoUbicacion.Aceptada, r.Estado);
        }

        [Fact]
        public void Presencial_en_Mar_del_Plata_se_descarta()
        {
            var r = Filtro.Evaluar(Oferta("no_remote", ciudades: "Mar del Plata (Argentina)"));
            Assert.Equal(EstadoUbicacion.Descartada, r.Estado);
        }

        [Fact]
        public void Hibrida_en_Mar_del_Plata_se_acepta()
        {
            var r = Filtro.Evaluar(Oferta("hybrid", ciudades: "Mar del Plata (Argentina)"));
            Assert.Equal(EstadoUbicacion.Aceptada, r.Estado);
        }

        // ---- Otras provincias y exterior ----

        [Fact]
        public void Presencial_en_Cordoba_se_descarta()
        {
            var r = Filtro.Evaluar(Oferta("no_remote", ciudades: "Córdoba (Argentina)"));
            Assert.Equal(EstadoUbicacion.Descartada, r.Estado);
        }

        [Fact]
        public void Hibrida_en_Cordoba_se_descarta()
        {
            var r = Filtro.Evaluar(Oferta("hybrid", ciudades: "Córdoba (Argentina)"));
            Assert.Equal(EstadoUbicacion.Descartada, r.Estado);
        }

        [Fact]
        public void Presencial_en_Chile_se_descarta()
        {
            var r = Filtro.Evaluar(Oferta("no_remote", ciudades: "Santiago (Chile)"));
            Assert.Equal(EstadoUbicacion.Descartada, r.Estado);
        }

        // ---- Datos insuficientes ----

        [Fact]
        public void Presencial_en_Argentina_sin_ciudad_queda_para_revisar()
        {
            var r = Filtro.Evaluar(Oferta("no_remote", pais: "Argentina"));
            Assert.Equal(EstadoUbicacion.Revisar, r.Estado);
        }

        [Fact]
        public void Presencial_en_ciudad_desconocida_de_Argentina_queda_para_revisar()
        {
            var r = Filtro.Evaluar(Oferta("no_remote", ciudades: "Ciudad Imaginaria (Argentina)"));
            Assert.Equal(EstadoUbicacion.Revisar, r.Estado);
        }

        [Fact]
        public void Oferta_de_Gmail_sin_modalidad_queda_para_revisar()
        {
            var r = Filtro.Evaluar(Oferta(null));
            Assert.Equal(EstadoUbicacion.Revisar, r.Estado);
        }

        // ---- Distancia ----

        [Fact]
        public void Distancia_de_Berazategui_a_CABA_es_de_unos_24_km()
        {
            var km = FiltroUbicacion.DistanciaKm(-34.771211, -58.244316, -34.6037, -58.3816);
            Assert.InRange(km, 20, 30);
        }
    }
}
