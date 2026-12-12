using MYV.Entities.Catalog;
using MYV.Entities.Patients;

namespace MYV.Entities.Appointments;

public class Appointment
{
    public Guid Id { get; set; }
    public Guid PatientId { get; set; }
    public Patient Patient { get; set; } = null!;
    public Guid ServiceId { get; set; }
    public Service Service { get; set; } = null!;

    /// <summary>Inicio del turno, UTC.</summary>
    public DateTime StartAt { get; set; }

    /// <summary>Fin del turno, UTC. Siempre StartAt + duración del servicio.</summary>
    public DateTime EndAt { get; set; }

    public AppointmentStatus Status { get; private set; } = AppointmentStatus.Pending;
    public string? PatientNotes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ApprovedAt { get; private set; }
    public DateTime? RejectedAt { get; private set; }
    public DateTime? CancelledAt { get; private set; }
    public DateTime? ExpiredAt { get; private set; }
    public string? ReviewedByUserId { get; private set; }
    public string? CancelledByUserId { get; private set; }
    public string? RejectionReason { get; private set; }
    public string? CancellationReason { get; private set; }
    public string? ExpirationReason { get; private set; }

    public void Approve(string reviewedByUserId, DateTime nowUtc)
    {
        EnsurePending(nameof(Approve));
        Status = AppointmentStatus.Approved;
        ApprovedAt = nowUtc;
        ReviewedByUserId = reviewedByUserId;
        UpdatedAt = nowUtc;
    }

    public void Reject(string reviewedByUserId, string reason, DateTime nowUtc)
    {
        EnsurePending(nameof(Reject));
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("Rejection reason is required.");
        Status = AppointmentStatus.Rejected;
        RejectedAt = nowUtc;
        ReviewedByUserId = reviewedByUserId;
        RejectionReason = reason;
        UpdatedAt = nowUtc;
    }

    public void Cancel(string? cancelledByUserId, string? reason, DateTime nowUtc)
    {
        if (Status is not (AppointmentStatus.Pending or AppointmentStatus.Approved))
            throw new DomainException($"Cannot cancel an appointment in status {Status}.");
        Status = AppointmentStatus.Cancelled;
        CancelledAt = nowUtc;
        CancelledByUserId = cancelledByUserId;
        CancellationReason = reason;
        UpdatedAt = nowUtc;
    }

    public void Expire(string reason, DateTime nowUtc)
    {
        EnsurePending(nameof(Expire));
        Status = AppointmentStatus.Expired;
        ExpiredAt = nowUtc;
        ExpirationReason = reason;
        UpdatedAt = nowUtc;
    }

    private void EnsurePending(string operation)
    {
        if (Status != AppointmentStatus.Pending)
            throw new DomainException($"Cannot {operation} an appointment in status {Status}.");
    }
}
