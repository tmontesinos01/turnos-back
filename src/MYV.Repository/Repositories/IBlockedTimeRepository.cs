using MYV.Entities.Agenda;

namespace MYV.Repository.Repositories;

public interface IBlockedTimeRepository
{
    Task<ProfessionalBlockedTime?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ProfessionalBlockedTime>> ListOverlappingAsync(DateTime startUtc, DateTime endUtc, CancellationToken ct = default);
    Task<IReadOnlyList<ProfessionalBlockedTime>> ListFromAsync(DateTime fromUtc, CancellationToken ct = default);
    void Add(ProfessionalBlockedTime blockedTime);
    void Remove(ProfessionalBlockedTime blockedTime);
}
