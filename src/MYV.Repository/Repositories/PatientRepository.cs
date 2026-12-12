using Microsoft.EntityFrameworkCore;
using MYV.Entities.Patients;

namespace MYV.Repository.Repositories;

public class PatientRepository : IPatientRepository
{
    private readonly AppDbContext _db;
    public PatientRepository(AppDbContext db) => _db = db;

    public Task<Patient?> GetByUserIdAsync(string userId, CancellationToken ct = default)
        => _db.Patients.FirstOrDefaultAsync(p => p.UserId == userId, ct);

    public Task<Patient?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Patients.FirstOrDefaultAsync(p => p.Id == id, ct);

    public void Add(Patient patient) => _db.Patients.Add(patient);
}
