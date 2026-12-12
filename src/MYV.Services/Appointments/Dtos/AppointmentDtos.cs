using System.ComponentModel.DataAnnotations;

namespace MYV.Services.Appointments.Dtos;

/// <summary>Solicitud de turno. StartAt debe ser un slot exacto de GET /api/availability.</summary>
public class CreateAppointmentRequestDto
{
    /// <example>3fa85f64-5717-4562-b3fc-2c963f66afa6</example>
    [Required]
    public Guid ServiceId { get; set; }

    /// <example>2030-01-07T12:00:00Z</example>
    [Required]
    public DateTimeOffset StartAt { get; set; }

    /// <example>Primera consulta, vengo con estudios previos.</example>
    [MaxLength(1000)]
    public string? PatientNotes { get; set; }
}

/// <summary>Vista resumida de una solicitud/turno.</summary>
public class AppointmentResponseDto
{
    /// <example>3fa85f64-5717-4562-b3fc-2c963f66afa6</example>
    public Guid Id { get; set; }

    /// <example>2030-01-07T12:00:00Z</example>
    public DateTimeOffset StartAt { get; set; }

    /// <example>2030-01-07T12:45:00Z</example>
    public DateTimeOffset EndAt { get; set; }

    /// <example>Pending</example>
    public string Status { get; set; } = null!;

    /// <example>Consulta odontológica</example>
    public string ServiceName { get; set; } = null!;
    public Guid ServiceId { get; set; }

    /// <example>María</example>
    public string? PatientFirstName { get; set; }

    /// <example>Gómez</example>
    public string? PatientLastName { get; set; }
}

/// <summary>Vista completa con fechas de revisión y motivos.</summary>
public class AppointmentDetailResponseDto : AppointmentResponseDto
{
    /// <example>Vengo con estudios previos.</example>
    public string? PatientNotes { get; set; }

    /// <example>2030-01-05T10:00:00Z</example>
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset? RejectedAt { get; set; }
    public DateTimeOffset? CancelledAt { get; set; }
    public DateTimeOffset? ExpiredAt { get; set; }
    /// <example>3fa85f64-5717-4562-b3fc-2c963f66afa6</example>
    public string? ReviewedByUserId { get; set; }
    public string? RejectionReason { get; set; }
    public string? CancellationReason { get; set; }
    public string? ExpirationReason { get; set; }
}

/// <summary>Rechazo de una solicitud pendiente.</summary>
public class RejectAppointmentRequestDto
{
    /// <example>El profesional no atiende ese día.</example>
    [Required, MaxLength(500)]
    public string Reason { get; set; } = null!;
}

/// <summary>Cancelación de un turno (motivo opcional).</summary>
public class CancelAppointmentRequestDto
{
    /// <example>No puedo asistir.</example>
    [MaxLength(500)]
    public string? Reason { get; set; }
}
