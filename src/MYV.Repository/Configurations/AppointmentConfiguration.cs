using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MYV.Entities.Appointments;

namespace MYV.Repository.Configurations;

public class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    public void Configure(EntityTypeBuilder<Appointment> b)
    {
        b.ToTable("appointments", t => t.HasCheckConstraint("ck_appointments_end", "\"EndAt\" > \"StartAt\""));
        b.HasKey(a => a.Id);
        b.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.PatientNotes).HasMaxLength(1000);
        b.Property(a => a.RejectionReason).HasMaxLength(500);
        b.Property(a => a.CancellationReason).HasMaxLength(500);
        b.Property(a => a.ExpirationReason).HasMaxLength(500);
        b.HasIndex(a => new { a.Status, a.StartAt });
        b.HasIndex(a => new { a.PatientId, a.StartAt });
        b.HasOne(a => a.Patient).WithMany(p => p.Appointments).HasForeignKey(a => a.PatientId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Service).WithMany(s => s.Appointments).HasForeignKey(a => a.ServiceId).OnDelete(DeleteBehavior.Restrict);
    }
}
