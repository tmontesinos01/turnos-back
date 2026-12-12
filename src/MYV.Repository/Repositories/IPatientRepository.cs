using MYV.Entities.Patients;

namespace MYV.Repository.Repositories;

public interface IPatientRepository
{
    Task<Patient?> GetByUserIdAsync(string userId, CancellationToken ct = default);
    Task<Patient?> GetByIdAsync(Guid id, CancellationToken ct = default);
    void Add(Patient patient);
}
