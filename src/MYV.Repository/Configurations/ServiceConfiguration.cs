using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MYV.Entities.Catalog;

namespace MYV.Repository.Configurations;

public class ServiceConfiguration : IEntityTypeConfiguration<Service>
{
    public void Configure(EntityTypeBuilder<Service> b)
    {
        b.ToTable("services", t => t.HasCheckConstraint("ck_services_duration", "\"DurationMinutes\" > 0"));
        b.HasKey(s => s.Id);
        b.Property(s => s.Name).HasMaxLength(150).IsRequired();
        b.Property(s => s.Description).HasMaxLength(1000);
        b.HasIndex(s => s.Name).IsUnique();
    }
}
