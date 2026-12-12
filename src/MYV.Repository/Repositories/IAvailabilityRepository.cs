using MYV.Entities.Agenda;

namespace MYV.Repository.Repositories;

public interface IAvailabilityRepository
{
    Task<IReadOnlyList<ProfessionalAvailability>> ListAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ProfessionalAvailability>> ListActiveForDayAsync(DayOfWeek day, CancellationToken ct = default);
    void RemoveAll(IEnumerable<ProfessionalAvailability> items);
    void AddRange(IEnumerable<ProfessionalAvailability> items);
}
