using Microsoft.EntityFrameworkCore;
using MYV.Entities.Catalog;

namespace MYV.Repository.Repositories;

public class ServiceRepository : IServiceRepository
{
    private readonly AppDbContext _db;
    public ServiceRepository(AppDbContext db) => _db = db;

    public Task<Service?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => _db.Services.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<Service>> ListActiveAsync(CancellationToken ct = default)
        => await _db.Services.Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(ct);

    public Task<bool> ExistsByNameAsync(string name, CancellationToken ct = default)
        => _db.Services.AnyAsync(s => s.Name == name, ct);

    public void Add(Service service) => _db.Services.Add(service);
}
