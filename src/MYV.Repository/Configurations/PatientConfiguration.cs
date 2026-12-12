using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MYV.Entities.Patients;

namespace MYV.Repository.Configurations;

public class PatientConfiguration : IEntityTypeConfiguration<Patient>
{
    public void Configure(EntityTypeBuilder<Patient> b)
    {
        b.ToTable("patients");
        b.HasKey(p => p.Id);
        b.Property(p => p.FirstName).HasMaxLength(100).IsRequired();
        b.Property(p => p.LastName).HasMaxLength(100).IsRequired();
        b.Property(p => p.DocumentNumber).HasMaxLength(50).IsRequired();
        b.Property(p => p.Phone).HasMaxLength(50);
        b.HasIndex(p => p.UserId).IsUnique();
        b.HasIndex(p => p.DocumentNumber).IsUnique();
        b.HasOne(p => p.User).WithOne(u => u.Patient).HasForeignKey<Patient>(p => p.UserId);
    }
}
