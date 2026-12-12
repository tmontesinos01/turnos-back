using Microsoft.Extensions.Options;
using MYV.Repository.Repositories;
using MYV.Services.Availability.Dtos;
using MYV.Services.Common;

namespace MYV.Services.Availability;

public class AvailabilityService
{
    private readonly IServiceRepository _services;
    private readonly AvailabilitySlotProvider _slotProvider;
    private readonly ITimeZoneService _timeZone;
    private readonly ClinicOptions _clinic;

    public AvailabilityService(
        IServiceRepository services,
        AvailabilitySlotProvider slotProvider,
        ITimeZoneService timeZone,
        IOptions<ClinicOptions> clinic)
    {
        _services = services;
        _slotProvider = slotProvider;
        _timeZone = timeZone;
        _clinic = clinic.Value;
    }

    public async Task<AvailabilityResponseDto> GetAvailabilityAsync(Guid serviceId, DateOnly date, CancellationToken ct = default)
    {
        var service = await _services.GetByIdAsync(serviceId, ct);
        if (service is null || !service.IsActive)
            throw new NotFoundException($"Servicio {serviceId} no encontrado.");

        var slots = await _slotProvider.ComputeSlotsAsync(service.DurationMinutes, date, ct);

        return new AvailabilityResponseDto
        {
            Date = date,
            ServiceId = service.Id,
            ServiceName = service.Name,
            DurationMinutes = service.DurationMinutes,
            TimeZone = _timeZone.TimeZone.Id,
            ProfessionalName = _clinic.ProfessionalName,
            Slots = slots.Select(s => new SlotDto
            {
                StartAt = new DateTimeOffset(s.StartUtc, TimeSpan.Zero),
                EndAt = new DateTimeOffset(s.EndUtc, TimeSpan.Zero),
                LocalStart = _timeZone.UtcToLocal(s.StartUtc).ToString("HH:mm"),
            }).ToList(),
        };
    }
}
