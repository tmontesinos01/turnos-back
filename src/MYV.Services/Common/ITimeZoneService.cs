using Microsoft.Extensions.Options;

namespace MYV.Services.Common;

public interface ITimeZoneService
{
    TimeZoneInfo TimeZone { get; }

    /// <summary>Convierte una fecha+hora local de la clínica a UTC.</summary>
    DateTime LocalToUtc(DateOnly date, TimeOnly time);

    /// <summary>Convierte un instante UTC a la hora local de la clínica.</summary>
    DateTime UtcToLocal(DateTime utc);

    /// <summary>Fecha local de la clínica correspondiente a un instante UTC.</summary>
    DateOnly LocalDateOf(DateTime utc);
}

public class TimeZoneService : ITimeZoneService
{
    public TimeZoneService(IOptions<ClinicOptions> options)
        => TimeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);

    public TimeZoneInfo TimeZone { get; }

    public DateTime LocalToUtc(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time);
        return TimeZoneInfo.ConvertTimeToUtc(local, TimeZone);
    }

    public DateTime UtcToLocal(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZone);

    public DateOnly LocalDateOf(DateTime utc)
        => DateOnly.FromDateTime(UtcToLocal(utc));
}
