using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MYV.Entities.Agenda;

namespace MYV.Repository.Configurations;

public class ProfessionalAvailabilityConfiguration : IEntityTypeConfiguration<ProfessionalAvailability>
{
    public void Configure(EntityTypeBuilder<ProfessionalAvailability> b)
    {
        b.ToTable("professional_availabilities", t => t.HasCheckConstraint("ck_avail_end", "\"EndTime\" > \"StartTime\""));
        b.HasKey(a => a.Id);
        b.Property(a => a.DayOfWeek).HasConversion<string>().HasMaxLength(10);
        b.HasIndex(a => a.DayOfWeek);
    }
}
