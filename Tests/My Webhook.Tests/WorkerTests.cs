using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using My_Webhook.DTOs;
using My_Webhook.IServices;
using My_Webhook.Services;

namespace My_Webhook.Tests
{
    public class WorkerTests
    {
        [Fact]
        public async Task StartAsync_HoraInvalida_FinalizaSinEjecutarElCiclo()
        {
            var cicloEjecutado = false;
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Ciclo:HoraEjecucion"] = "hora-invalida",
                    ["Ciclo:EjecutarAlIniciar"] = "true",
                })
                .Build();

            var fuente = new FuenteContadora(() => cicloEjecutado = true);
            var worker = new Worker(
                NullLogger<Worker>.Instance,
                config,
                [fuente],
                null!,
                null!,
                null!,
                null!,
                null!);

            await worker.StartAsync(CancellationToken.None);
            await worker.StopAsync(CancellationToken.None);

            Assert.False(cicloEjecutado);
        }

        private sealed class FuenteContadora(Action alEjecutar) : IFuenteOfertas
        {
            public Task<IReadOnlyList<OfertaEncontrada>> ObtenerOfertasAsync(CancellationToken ct)
            {
                alEjecutar();
                return Task.FromResult<IReadOnlyList<OfertaEncontrada>>([]);
            }
        }
    }
}
