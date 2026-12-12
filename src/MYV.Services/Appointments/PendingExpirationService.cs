using Microsoft.Extensions.Logging;
using MYV.Entities.Appointments;
using MYV.Repository.Repositories;
using MYV.Repository.UnitOfWork;

namespace MYV.Services.Appointments;

/// <summary>Marca como Expired las solicitudes Pending cuyo StartAt ya pasó.</summary>
public class PendingExpirationService
{
    public const string DefaultExpirationReason = "Start time passed without review";

    private readonly IUnitOfWork _uow;
    private readonly IAppointmentRepository _appointments;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PendingExpirationService> _logger;

    public PendingExpirationService(IUnitOfWork uow, IAppointmentRepository appointments,
        TimeProvider timeProvider, ILogger<PendingExpirationService> logger)
    {
        _uow = uow;
        _appointments = appointments;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<int> ExpirePendingAsync(CancellationToken ct = default)
    {
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        try
        {
            return await _uow.ExecuteSerializableAsync(async c =>
            {
                var pending = await _appointments.ListPendingExpiredAsync(now, c);
                foreach (var appointment in pending)
                    appointment.Expire(DefaultExpirationReason, now);
                return pending.Count;
            }, ct);
        }
        catch (SerializationRetryExhaustedException ex)
        {
            _logger.LogWarning(ex, "No se pudieron vencer solicitudes pendientes por concurrencia.");
            return 0;
        }
    }
}
