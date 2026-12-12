using System.ComponentModel.DataAnnotations;

namespace MYV.Services.Agenda.Dtos;

/// <summary>Franja horaria de un día de la semana (hora local de la clínica).</summary>
public class AvailabilityWindowDto
{
    /// <example>Monday</example>
    [Required]
    public DayOfWeek DayOfWeek { get; set; }

    /// <example>09:00</example>
    [Required]
    public TimeOnly StartTime { get; set; }

    /// <example>13:00</example>
    public TimeOnly EndTime { get; set; }
}

/// <summary>Reemplaza toda la agenda semanal. Los turnos aprobados existentes no se modifican.</summary>
public class UpdateAvailabilityRequestDto
{
    [Required]
    public List<AvailabilityWindowDto> Windows { get; set; } = new();
}

/// <summary>Nuevo bloqueo de agenda. StartAt debe ser futuro y EndAt mayor que StartAt.</summary>
public class CreateBlockedTimeRequestDto
{
    /// <example>2030-01-10T15:00:00Z</example>
    [Required]
    public DateTimeOffset StartAt { get; set; }

    /// <example>2030-01-10T18:00:00Z</example>
    [Required]
    public DateTimeOffset EndAt { get; set; }

    /// <example>Licencia médica</example>
    [MaxLength(500)]
    public string? Reason { get; set; }
}

/// <summary>Bloqueo vigente de la agenda.</summary>
public class BlockedTimeResponseDto
{
    /// <example>3fa85f64-5717-4562-b3fc-2c963f66afa6</example>
    public Guid Id { get; set; }

    /// <example>2030-01-10T15:00:00Z</example>
    public DateTimeOffset StartAt { get; set; }

    /// <example>2030-01-10T18:00:00Z</example>
    public DateTimeOffset EndAt { get; set; }

    /// <example>Licencia médica</example>
    public string? Reason { get; set; }
}
