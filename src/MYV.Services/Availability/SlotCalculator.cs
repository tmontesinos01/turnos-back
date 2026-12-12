using MYV.Entities.Agenda;
using MYV.Entities.Appointments;

namespace MYV.Services.Availability;

public record TimeWindow(DateTime StartUtc, DateTime EndUtc)
{
    public bool Overlaps(TimeWindow other) => StartUtc < other.EndUtc && other.StartUtc < EndUtc;
}

/// <summary>
/// Cálculo puro de slots disponibles: sin acceso a base de datos ni configuración.
/// Todos los DateTime de entrada/salida son UTC (Kind=Utc).
/// </summary>
public static class SlotCalculator
{
    /// <summary>
    /// Genera los slots reservables de <paramref name="date"/> (fecha local de la clínica)
    /// para un servicio de <paramref name="durationMinutes"/>.
    /// Descarta slots pasados, más allá de <paramref name="maxBookingDaysAhead"/> días,
    /// o solapados con turnos aprobados o bloqueos. Los Pending no restan disponibilidad.
    /// </summary>
    public static IReadOnlyList<TimeWindow> Compute(
        DateOnly date,
        int durationMinutes,
        int slotIntervalMinutes,
        int maxBookingDaysAhead,
        IReadOnlyList<ProfessionalAvailability> windows,
        IReadOnlyList<TimeWindow> approvedAppointments,
        IReadOnlyList<TimeWindow> blockedTimes,
        TimeZoneInfo timeZone,
        DateTime nowUtc)
    {
        var duration = TimeSpan.FromMinutes(durationMinutes);
        var interval = TimeSpan.FromMinutes(slotIntervalMinutes);
        var maxDate = DateOnly.FromDateTime(
            TimeZoneInfo.ConvertTimeFromUtc(nowUtc, timeZone)).AddDays(maxBookingDaysAhead);
        if (date > maxDate)
            return Array.Empty<TimeWindow>();

        var slots = new List<TimeWindow>();
        foreach (var window in windows.Where(w => w.DayOfWeek == date.DayOfWeek && w.IsActive))
        {
            var cursor = window.StartTime.ToTimeSpan();
            var windowEnd = window.EndTime.ToTimeSpan();
            while (cursor + duration <= windowEnd)
            {
                var startUtc = DateTime.SpecifyKind(
                    TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.FromTimeSpan(cursor)), timeZone), DateTimeKind.Utc);
                var slot = new TimeWindow(startUtc, startUtc + duration);

                if (slot.StartUtc >= nowUtc
                    && !approvedAppointments.Any(slot.Overlaps)
                    && !blockedTimes.Any(slot.Overlaps))
                {
                    slots.Add(slot);
                }
                cursor += interval;
            }
        }
        return slots;
    }

    /// <summary>Indica si <paramref name="candidateStartUtc"/> es exactamente uno de los slots computados.</summary>
    public static bool IsExactSlot(DateTime candidateStartUtc, IReadOnlyList<TimeWindow> slots)
        => slots.Any(s => s.StartUtc == candidateStartUtc);
}
