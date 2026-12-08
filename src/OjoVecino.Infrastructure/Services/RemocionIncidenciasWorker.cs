using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OjoVecino.Application.Common.Interfaces;

namespace OjoVecino.Infrastructure.Services;

public sealed partial class RemocionIncidenciasWorker : BackgroundService
{
    private static readonly TimeSpan HoraEjecucionUtc = new(6, 0, 0);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<RemocionIncidenciasWorker> _logger;

    public RemocionIncidenciasWorker(IServiceScopeFactory scopeFactory, ILogger<RemocionIncidenciasWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Catch-up al arrancar (idempotente).
        await EjecutarSeguroAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = CalcularDelayHastaProximaEjecucion(DateTime.UtcNow);
            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            await EjecutarSeguroAsync(stoppingToken);
        }
    }

    internal static TimeSpan CalcularDelayHastaProximaEjecucion(DateTime utcNow)
    {
        var hoy = utcNow.Date.Add(HoraEjecucionUtc);
        var proxima = utcNow < hoy ? hoy : utcNow.Date.AddDays(1).Add(HoraEjecucionUtc);
        var delay = proxima - utcNow;
        return delay <= TimeSpan.Zero ? TimeSpan.FromDays(1) : delay;
    }

    private async Task EjecutarSeguroAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IRemocionIncidenciasService>();
            await service.EjecutarAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogErrorWorker(_logger, ex);
        }
    }

    [LoggerMessage(EventId = 3, Level = LogLevel.Error, Message = "Error al ejecutar el worker de remoción de incidencias.")]
    private static partial void LogErrorWorker(ILogger logger, Exception exception);
}
