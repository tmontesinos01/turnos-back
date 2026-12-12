namespace MYV.Entities.Agenda;

public class ProfessionalAvailability
{
    public Guid Id { get; set; }
    public DayOfWeek DayOfWeek { get; set; }

    /// <summary>Hora local de inicio de la franja.</summary>
    public TimeOnly StartTime { get; set; }

    /// <summary>Hora local de fin de la franja.</summary>
    public TimeOnly EndTime { get; set; }

    public bool IsActive { get; set; } = true;
}
