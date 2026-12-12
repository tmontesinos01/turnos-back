using Microsoft.EntityFrameworkCore;
using MYV.Entities.Appointments;

namespace MYV.Repository.Repositories;

public class AppointmentRepository : IAppointmentRepository
{
    private readonly AppDbContext _db;
    public AppointmentRepository(AppDbContext db) => _db = db;

    public Task<Appointment?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Appointments
            .Include(a => a.Patient)
            .Include(a => a.Service)
            .FirstOrDefaultAsync(a => a.Id == id, ct);

    public void Add(Appointment appointment) => _db.Appointments.Add(appointment);

    public async Task<IReadOnlyList<Appointment>> ListByPatientAsync(Guid patientId, CancellationToken ct = default)
        => await _db.Appointments
            .Include(a => a.Service)
            .Where(a => a.PatientId == patientId)
            .OrderByDescending(a => a.StartAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Appointment>> ListPendingExpiredAsync(DateTime nowUtc, CancellationToken ct = default)
        => await _db.Appointments
            .Where(a => a.Status == AppointmentStatus.Pending && a.StartAt <= nowUtc)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Appointment>> ListOverlappingAsync(DateTime startUtc, DateTime endUtc,
        IEnumerable<AppointmentStatus> statuses, Guid? excludeId = null, CancellationToken ct = default)
        => await _db.Appointments
            .Include(a => a.Patient)
            .Where(a => statuses.Contains(a.Status)
                        && a.StartAt < endUtc && startUtc < a.EndAt
                        && (excludeId == null || a.Id != excludeId))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Appointment>> ListRequestsAsync(AppointmentStatus? status, DateOnly? date,
        Guid? serviceId, TimeZoneInfo tz, CancellationToken ct = default)
    {
        var q = _db.Appointments.Include(a => a.Patient).Include(a => a.Service).AsQueryable();
        if (status is not null) q = q.Where(a => a.Status == status);
        if (serviceId is not null) q = q.Where(a => a.ServiceId == serviceId);
        if (date is not null)
        {
            var fromUtc = TimeZoneInfo.ConvertTimeToUtc(date.Value.ToDateTime(TimeOnly.MinValue), tz);
            var toUtc = TimeZoneInfo.ConvertTimeToUtc(date.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), tz);
            q = q.Where(a => a.StartAt >= fromUtc && a.StartAt < toUtc);
        }
        return await q.OrderBy(a => a.StartAt).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<Appointment>> ListApprovedBetweenAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default)
        => await _db.Appointments
            .Include(a => a.Patient)
            .Include(a => a.Service)
            .Where(a => a.Status == AppointmentStatus.Approved && a.StartAt < toUtc && fromUtc < a.EndAt)
            .OrderBy(a => a.StartAt)
            .ToListAsync(ct);
}
