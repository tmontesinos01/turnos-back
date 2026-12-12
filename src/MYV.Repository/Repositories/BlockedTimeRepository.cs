using Microsoft.EntityFrameworkCore;
using MYV.Entities.Agenda;

namespace MYV.Repository.Repositories;

public class BlockedTimeRepository : IBlockedTimeRepository
{
    private readonly AppDbContext _db;
    public BlockedTimeRepository(AppDbContext db) => _db = db;

    public Task<ProfessionalBlockedTime?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.ProfessionalBlockedTimes.FirstOrDefaultAsync(b => b.Id == id, ct);

    public async Task<IReadOnlyList<ProfessionalBlockedTime>> ListOverlappingAsync(DateTime startUtc, DateTime endUtc, CancellationToken ct = default)
        => await _db.ProfessionalBlockedTimes
            .Where(b => b.StartAt < endUtc && startUtc < b.EndAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ProfessionalBlockedTime>> ListFromAsync(DateTime fromUtc, CancellationToken ct = default)
        => await _db.ProfessionalBlockedTimes
            .Where(b => b.EndAt > fromUtc)
            .OrderBy(b => b.StartAt)
            .ToListAsync(ct);

    public void Add(ProfessionalBlockedTime blockedTime) => _db.ProfessionalBlockedTimes.Add(blockedTime);
    public void Remove(ProfessionalBlockedTime blockedTime) => _db.ProfessionalBlockedTimes.Remove(blockedTime);
}
