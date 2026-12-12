using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MYV.Entities.Agenda;

namespace MYV.Repository.Configurations;

public class ProfessionalBlockedTimeConfiguration : IEntityTypeConfiguration<ProfessionalBlockedTime>
{
    public void Configure(EntityTypeBuilder<ProfessionalBlockedTime> b)
    {
        b.ToTable("professional_blocked_times", t => t.HasCheckConstraint("ck_blocked_end", "\"EndAt\" > \"StartAt\""));
        b.HasKey(x => x.Id);
        b.Property(x => x.Reason).HasMaxLength(500);
        b.HasIndex(x => x.StartAt);
    }
}
