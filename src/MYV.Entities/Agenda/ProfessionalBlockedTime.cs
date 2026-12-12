namespace MYV.Entities.Agenda;

public class ProfessionalBlockedTime
{
    public Guid Id { get; set; }

    /// <summary>Inicio del bloqueo, UTC.</summary>
    public DateTime StartAt { get; set; }

    /// <summary>Fin del bloqueo, UTC.</summary>
    public DateTime EndAt { get; set; }

    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedByUserId { get; set; }
}
