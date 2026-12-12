using Microsoft.Extensions.Options;
using MYV.Entities.Appointments;
using MYV.Repository.Repositories;
using MYV.Services.Common;

namespace MYV.Services.Availability;

/// <summary>
/// Slots (UTC) de una fecha local de la clínica para una duración dada.
/// Única fuente de la lógica GET /api/availability y de la validación al crear solicitudes.
/// Puede usarse dentro de callbacks de transacciones serializables.
/// </summary>
public class AvailabilitySlotProvider
{
    private readonly IAvailabilityRepository _availability;
    private readonly IAppointmentRepository _appointments;
    private readonly IBlockedTimeRepository _blockedTimes;
    private readonly ITimeZoneService _timeZone;
    private readonly TimeProvider _timeProvider;
    private readonly ClinicOptions _clinic;

    public AvailabilitySlotProvider(
        IAvailabilityRepository availability,
        IAppointmentRepository appointments,
        IBlockedTimeRepository blockedTimes,
        ITimeZoneService timeZone,
        TimeProvider timeProvider,
        IOptions<ClinicOptions> clinic)
    {
        _availability = availability;
        _appointments = appointments;
        _blockedTimes = blockedTimes;
        _timeZone = timeZone;
        _timeProvider = timeProvider;
        _clinic = clinic.Value;
    }

    public async Task<IReadOnlyList<TimeWindow>> ComputeSlotsAsync(
        int durationMinutes, DateOnly localDate, CancellationToken ct = default)
    {
        var windows = await _availability.ListActiveForDayAsync(localDate.DayOfWeek, ct);
        if (windows.Count == 0)
            return Array.Empty<TimeWindow>();

        var dayStartUtc = _timeZone.LocalToUtc(localDate, TimeOnly.MinValue);
        var dayEndUtc = _timeZone.LocalToUtc(localDate.AddDays(1), TimeOnly.MinValue);

        var approved = await _appointments.ListOverlappingAsync(dayStartUtc, dayEndUtc,
            new[] { AppointmentStatus.Approved }, ct: ct);
        var blocked = await _blockedTimes.ListOverlappingAsync(dayStartUtc, dayEndUtc, ct);

        return SlotCalculator.Compute(
            localDate, durationMinutes, _clinic.SlotIntervalMinutes, _clinic.MaxBookingDaysAhead,
            windows,
            approved.Select(a => new TimeWindow(a.StartAt, a.EndAt)).ToList(),
            blocked.Select(b => new TimeWindow(b.StartAt, b.EndAt)).ToList(),
            _timeZone.TimeZone,
            _timeProvider.GetUtcNow().UtcDateTime);
    }
}
