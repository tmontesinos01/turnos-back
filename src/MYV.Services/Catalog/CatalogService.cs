using MYV.Repository.Repositories;
using MYV.Services.Catalog.Dtos;
using MYV.Services.Common;

namespace MYV.Services.Catalog;

public class CatalogService
{
    private readonly IServiceRepository _services;

    public CatalogService(IServiceRepository services) => _services = services;

    public async Task<IReadOnlyList<ServiceResponseDto>> ListActiveAsync(CancellationToken ct = default)
        => (await _services.ListActiveAsync(ct)).Select(Map).ToList();

    public async Task<ServiceResponseDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var service = await _services.GetByIdAsync(id, ct);
        if (service is null || !service.IsActive)
            throw new NotFoundException($"Servicio {id} no encontrado.");
        return Map(service);
    }

    internal static ServiceResponseDto Map(Entities.Catalog.Service s) => new()
    {
        Id = s.Id,
        Name = s.Name,
        Description = s.Description,
        DurationMinutes = s.DurationMinutes,
        IsActive = s.IsActive,
    };
}
