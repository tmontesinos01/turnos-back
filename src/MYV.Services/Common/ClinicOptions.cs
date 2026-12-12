namespace MYV.Services.Common;

public class ClinicOptions
{
    public const string SectionName = "Clinic";

    public string TimeZoneId { get; set; } = "America/Argentina/Buenos_Aires";
    public string ProfessionalName { get; set; } = "Profesional";
    public int SlotIntervalMinutes { get; set; } = 15;
    public int MaxBookingDaysAhead { get; set; } = 60;
    public int PendingExpirationCheckMinutes { get; set; } = 15;
    public bool PendingExpirationEnabled { get; set; } = true;
}
