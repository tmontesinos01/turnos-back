using Microsoft.Extensions.Options;
using MYV.Services.Appointments;
using MYV.Services.Common;

namespace MYV.Api.BackgroundJobs;

/// <summary>Marca como Expired las solicitudes Pending cuyo StartAt ya pasó, cada N minutos.</summary>
public class PendingExpirationWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<ClinicOptions> _clinic;
    private readonly ILogger<PendingExpirationWorker> _logger;

    public PendingExpirationWorker(IServiceScopeFactory scopeFactory, IOptions<ClinicOptions> clinic,
        ILogger<PendingExpirationWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _clinic = clinic;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            if (_clinic.Value.PendingExpirationEnabled)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<PendingExpirationService>();
                    var expired = await service.ExpirePendingAsync(stoppingToken);
                    if (expired > 0)
                        _logger.LogInformation("Se marcaron {Count} solicitudes pendientes como Expired.", expired);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error en PendingExpirationWorker; se reintenta en el próximo ciclo.");
                }
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(_clinic.Value.PendingExpirationCheckMinutes), stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }
}
