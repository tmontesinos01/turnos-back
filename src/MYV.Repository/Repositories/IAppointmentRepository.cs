using MYV.Entities.Appointments;

namespace MYV.Repository.Repositories;

public interface IAppointmentRepository
{
    Task<Appointment?> GetByIdAsync(Guid id, CancellationToken ct = default);
    void Add(Appointment appointment);
    Task<IReadOnlyList<Appointment>> ListByPatientAsync(Guid patientId, CancellationToken ct = default);
    Task<IReadOnlyList<Appointment>> ListPendingExpiredAsync(DateTime nowUtc, CancellationToken ct = default);

    /// <summary>Turnos en <paramref name="statuses"/> que se solapan con [start, end).</summary>
    Task<IReadOnlyList<Appointment>> ListOverlappingAsync(DateTime startUtc, DateTime endUtc,
        IEnumerable<AppointmentStatus> statuses, Guid? excludeId = null, CancellationToken ct = default);

    Task<IReadOnlyList<Appointment>> ListRequestsAsync(AppointmentStatus? status, DateOnly? date,
        Guid? serviceId, TimeZoneInfo tz, CancellationToken ct = default);

    Task<IReadOnlyList<Appointment>> ListApprovedBetweenAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
}
