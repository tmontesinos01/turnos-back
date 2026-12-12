using MYV.Entities.Agenda;
using MYV.Services.Availability;

namespace MYV.UnitTests;

public class SlotCalculatorTests
{
    private static readonly TimeZoneInfo BuenosAires =
        TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    // Lunes 2030-01-07, franja 09:00-13:00 local.
    private static readonly DateOnly Monday = new(2030, 1, 7);

    private static List<ProfessionalAvailability> MorningWindow() =>
    [
        new ProfessionalAvailability
        {
            Id = Guid.NewGuid(),
            DayOfWeek = DayOfWeek.Monday,
            StartTime = new TimeOnly(9, 0),
            EndTime = new TimeOnly(13, 0),
            IsActive = true,
        }
    ];

    private static DateTime Utc(int hour, int minute) =>
        new(2030, 1, 7, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void Compute_GeneratesSlotsEveryInterval_WithinWindow()
    {
        var now = Utc(10, 0); // 07:00 local (antes de la franja)
        var slots = SlotCalculator.Compute(Monday, 30, 15, 60, MorningWindow(),
            [], [], BuenosAires, now);

        // 09:00 a 12:30 inclusive (30 min): 15 slots.
        Assert.Equal(15, slots.Count);
        Assert.Equal(Utc(12, 0), slots.First().StartUtc); // 09:00 local = 12:00 UTC
        Assert.Equal(Utc(15, 30), slots.Last().StartUtc); // 12:30 local = 15:30 UTC
    }

    [Fact]
    public void Compute_EndAtEqualsStartPlusDuration()
    {
        var now = Utc(10, 0);
        var slots = SlotCalculator.Compute(Monday, 45, 15, 60, MorningWindow(),
            [], [], BuenosAires, now);

        var first = slots.First();
        Assert.Equal(first.StartUtc + TimeSpan.FromMinutes(45), first.EndUtc);
    }

    [Fact]
    public void Compute_DiscardsSlotsInThePast()
    {
        // 10:00 local = 13:00 UTC.
        var now = Utc(13, 0);
        var slots = SlotCalculator.Compute(Monday, 30, 15, 60, MorningWindow(),
            [], [], BuenosAires, now);

        Assert.All(slots, s => Assert.True(s.StartUtc >= now));
        Assert.Equal(Utc(13, 0), slots.First().StartUtc); // 10:00 local
    }

    [Fact]
    public void Compute_NoSlotsOutsideAvailability()
    {
        var sunday = new DateOnly(2030, 1, 12);
        var now = Utc(10, 0);
        var slots = SlotCalculator.Compute(sunday, 30, 15, 60, MorningWindow(),
            [], [], BuenosAires, now);

        Assert.Empty(slots);
    }

    [Fact]
    public void Compute_DiscardsSlotsOverlappingApproved()
    {
        var now = Utc(10, 0);
        var approved = new List<TimeWindow> { new(Utc(12, 0), Utc(12, 45)) }; // 09:00-09:45 local

        var slots = SlotCalculator.Compute(Monday, 30, 15, 60, MorningWindow(),
            approved, [], BuenosAires, now);

        // 09:00, 09:15, 09:30 chocan (a.Start < b.End && b.Start < a.End); 09:45 no.
        Assert.DoesNotContain(slots, s => s.StartUtc == Utc(12, 0));
        Assert.DoesNotContain(slots, s => s.StartUtc == Utc(12, 15));
        Assert.DoesNotContain(slots, s => s.StartUtc == Utc(12, 30));
        Assert.Contains(slots, s => s.StartUtc == Utc(12, 45));
    }

    [Fact]
    public void Compute_DiscardsSlotsOverlappingBlockedTimes()
    {
        var now = Utc(10, 0);
        var blocked = new List<TimeWindow> { new(Utc(14, 0), Utc(15, 0)) }; // 11:00-12:00 local

        var slots = SlotCalculator.Compute(Monday, 30, 15, 60, MorningWindow(),
            [], blocked, BuenosAires, now);

        Assert.All(slots, s =>
            Assert.False(s.StartUtc < Utc(15, 0) && Utc(14, 0) < s.EndUtc));
    }

    [Fact]
    public void Compute_DiscardsDaysBeyondMaxBookingDaysAhead()
    {
        var now = Utc(10, 0);
        var far = new DateOnly(2030, 3, 1); // ~54 días > 30
        var slots = SlotCalculator.Compute(far, 30, 15, 30,
            [new ProfessionalAvailability
            {
                Id = Guid.NewGuid(), DayOfWeek = far.DayOfWeek,
                StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(13, 0), IsActive = true,
            }],
            [], [], BuenosAires, now);

        Assert.Empty(slots);
    }

    [Fact]
    public void Compute_LocalMidnightMapsToNextUtcDay()
    {
        // Franja sábado 23:30-23:59 local → el slot UTC cae en domingo 02:30 UTC.
        var saturday = new DateOnly(2030, 1, 12);
        var windows = new List<ProfessionalAvailability>
        {
            new()
            {
                Id = Guid.NewGuid(), DayOfWeek = DayOfWeek.Saturday,
                StartTime = new TimeOnly(23, 30), EndTime = new TimeOnly(23, 59), IsActive = true,
            }
        };
        var now = Utc(1, 0); // muy temprano, todos los slots futuros

        var slots = SlotCalculator.Compute(saturday, 15, 15, 60, windows,
            [], [], BuenosAires, now);

        Assert.Single(slots);
        Assert.Equal(new DateOnly(2030, 1, 13), DateOnly.FromDateTime(slots[0].StartUtc));
        Assert.Equal(new TimeOnly(2, 30), TimeOnly.FromDateTime(slots[0].StartUtc)); // 23:30 + 3h
    }

    [Fact]
    public void IsExactSlot_MatchesComputedStarts()
    {
        var now = Utc(10, 0);
        var slots = SlotCalculator.Compute(Monday, 30, 15, 60, MorningWindow(),
            [], [], BuenosAires, now);

        Assert.True(SlotCalculator.IsExactSlot(Utc(12, 0), slots));
        Assert.False(SlotCalculator.IsExactSlot(Utc(12, 5), slots));
    }
}
