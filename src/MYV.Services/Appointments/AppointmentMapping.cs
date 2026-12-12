using MYV.Entities.Appointments;
using MYV.Services.Appointments.Dtos;

namespace MYV.Services.Appointments;

internal static class AppointmentMapping
{
    public static AppointmentResponseDto ToResponse(Appointment a) => new()
    {
        Id = a.Id,
        StartAt = new DateTimeOffset(DateTime.SpecifyKind(a.StartAt, DateTimeKind.Utc)),
        EndAt = new DateTimeOffset(DateTime.SpecifyKind(a.EndAt, DateTimeKind.Utc)),
        Status = a.Status.ToString(),
        ServiceId = a.ServiceId,
        ServiceName = a.Service?.Name ?? string.Empty,
        PatientFirstName = a.Patient?.FirstName,
        PatientLastName = a.Patient?.LastName,
    };

    public static AppointmentDetailResponseDto ToDetail(Appointment a) => new()
    {
        Id = a.Id,
        StartAt = new DateTimeOffset(DateTime.SpecifyKind(a.StartAt, DateTimeKind.Utc)),
        EndAt = new DateTimeOffset(DateTime.SpecifyKind(a.EndAt, DateTimeKind.Utc)),
        Status = a.Status.ToString(),
        ServiceId = a.ServiceId,
        ServiceName = a.Service?.Name ?? string.Empty,
        PatientFirstName = a.Patient?.FirstName,
        PatientLastName = a.Patient?.LastName,
        PatientNotes = a.PatientNotes,
        CreatedAt = new DateTimeOffset(DateTime.SpecifyKind(a.CreatedAt, DateTimeKind.Utc)),
        ApprovedAt = a.ApprovedAt is null ? null : new DateTimeOffset(DateTime.SpecifyKind(a.ApprovedAt.Value, DateTimeKind.Utc)),
        RejectedAt = a.RejectedAt is null ? null : new DateTimeOffset(DateTime.SpecifyKind(a.RejectedAt.Value, DateTimeKind.Utc)),
        CancelledAt = a.CancelledAt is null ? null : new DateTimeOffset(DateTime.SpecifyKind(a.CancelledAt.Value, DateTimeKind.Utc)),
        ExpiredAt = a.ExpiredAt is null ? null : new DateTimeOffset(DateTime.SpecifyKind(a.ExpiredAt.Value, DateTimeKind.Utc)),
        ReviewedByUserId = a.ReviewedByUserId,
        RejectionReason = a.RejectionReason,
        CancellationReason = a.CancellationReason,
        ExpirationReason = a.ExpirationReason,
    };
}
