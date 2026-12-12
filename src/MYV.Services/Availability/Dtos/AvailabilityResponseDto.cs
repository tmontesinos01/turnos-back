namespace MYV.Services.Availability.Dtos;

/// <summary>Disponibilidad de un día para un servicio.</summary>
public class AvailabilityResponseDto
{
    /// <example>2030-01-07</example>
    public DateOnly Date { get; set; }

    /// <example>3fa85f64-5717-4562-b3fc-2c963f66afa6</example>
    public Guid ServiceId { get; set; }

    /// <example>Consulta odontológica</example>
    public string ServiceName { get; set; } = null!;

    /// <example>30</example>
    public int DurationMinutes { get; set; }

    /// <example>America/Argentina/Buenos_Aires</example>
    public string TimeZone { get; set; } = null!;

    /// <example>Dra. Ejemplo</example>
    public string ProfessionalName { get; set; } = null!;

    public IReadOnlyList<SlotDto> Slots { get; set; } = Array.Empty<SlotDto>();
}

/// <summary>Slot reservable. Los instantes StartAt/EndAt son UTC.</summary>
public class SlotDto
{
    /// <example>2030-01-07T12:00:00Z</example>
    public DateTimeOffset StartAt { get; set; }

    /// <example>2030-01-07T12:45:00Z</example>
    public DateTimeOffset EndAt { get; set; }

    /// <example>09:00</example>
    public string LocalStart { get; set; } = null!;
}
