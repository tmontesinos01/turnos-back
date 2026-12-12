using Microsoft.EntityFrameworkCore;
using MYV.Entities.Agenda;

namespace MYV.Repository.Repositories;

public class AvailabilityRepository : IAvailabilityRepository
{
    private readonly AppDbContext _db;
    public AvailabilityRepository(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<ProfessionalAvailability>> ListAsync(CancellationToken ct = default)
        => await _db.ProfessionalAvailabilities
            .OrderBy(a => a.DayOfWeek).ThenBy(a => a.StartTime)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ProfessionalAvailability>> ListActiveForDayAsync(DayOfWeek day, CancellationToken ct = default)
        => await _db.ProfessionalAvailabilities
            .Where(a => a.DayOfWeek == day && a.IsActive)
            .OrderBy(a => a.StartTime)
            .ToListAsync(ct);

    public void RemoveAll(IEnumerable<ProfessionalAvailability> items) => _db.ProfessionalAvailabilities.RemoveRange(items);
    public void AddRange(IEnumerable<ProfessionalAvailability> items) => _db.ProfessionalAvailabilities.AddRange(items);
}
