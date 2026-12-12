using MYV.Entities;
using MYV.Entities.Appointments;

namespace MYV.UnitTests;

public class AppointmentTransitionsTests
{
    private static readonly DateTime Now = new(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static Appointment Pending() => new()
    {
        Id = Guid.NewGuid(),
        PatientId = Guid.NewGuid(),
        ServiceId = Guid.NewGuid(),
        StartAt = Now.AddDays(1),
        EndAt = Now.AddDays(1).AddMinutes(30),
    };

    [Fact]
    public void Approve_Pending_SetsApprovedFields()
    {
        var a = Pending();
        a.Approve("user-1", Now);

        Assert.Equal(AppointmentStatus.Approved, a.Status);
        Assert.Equal(Now, a.ApprovedAt);
        Assert.Equal("user-1", a.ReviewedByUserId);
        Assert.Equal(Now, a.UpdatedAt);
    }

    [Fact]
    public void Reject_Pending_RequiresReason()
    {
        var a = Pending();
        Assert.Throws<DomainException>(() => a.Reject("user-1", "  ", Now));

        a.Reject("user-1", "No hay lugar", Now);
        Assert.Equal(AppointmentStatus.Rejected, a.Status);
        Assert.Equal("No hay lugar", a.RejectionReason);
    }

    [Fact]
    public void Approve_Rejected_Throws()
    {
        var a = Pending();
        a.Reject("user-1", "motivo", Now);
        Assert.Throws<DomainException>(() => a.Approve("user-1", Now));
    }

    [Fact]
    public void Reject_Approved_Throws()
    {
        var a = Pending();
        a.Approve("user-1", Now);
        Assert.Throws<DomainException>(() => a.Reject("user-1", "motivo", Now));
    }

    [Fact]
    public void Cancel_PendingOrApproved_Works_FinalStatesThrow()
    {
        var a = Pending();
        a.Cancel(null, "motivo", Now);
        Assert.Equal(AppointmentStatus.Cancelled, a.Status);
        Assert.Throws<DomainException>(() => a.Cancel(null, null, Now));

        var b = Pending();
        b.Approve("user-1", Now);
        b.Cancel("user-1", null, Now);
        Assert.Equal(AppointmentStatus.Cancelled, b.Status);
    }

    [Fact]
    public void Expire_Pending_Works_OthersThrow()
    {
        var a = Pending();
        a.Expire("Start time passed without review", Now);
        Assert.Equal(AppointmentStatus.Expired, a.Status);
        Assert.Equal(Now, a.ExpiredAt);
        Assert.Equal("Start time passed without review", a.ExpirationReason);
        Assert.Throws<DomainException>(() => a.Expire("again", Now));

        var b = Pending();
        b.Approve("u", Now);
        Assert.Throws<DomainException>(() => b.Expire("x", Now));
    }
}
