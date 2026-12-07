using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClinicHub.Api.Data.Configurations;

public class WaitlistEntryConfiguration : IEntityTypeConfiguration<WaitlistEntry>
{
    public void Configure(EntityTypeBuilder<WaitlistEntry> builder)
    {
        builder.ToTable("WaitlistEntries");
        builder.Property(w => w.Status).HasConversion<string>().HasMaxLength(20);

        // A patient waits at most once per doctor and day.
        builder.HasIndex(w => new { w.DoctorId, w.PatientId, w.Date })
            .IsUnique()
            .HasFilter("[Status] = N'Waiting'")
            .HasDatabaseName("UX_WaitlistEntries_Doctor_Patient_Date_Waiting");

        // "Who is next in line for this doctor and day?"
        builder.HasIndex(w => new { w.DoctorId, w.Date, w.Status, w.CreatedAtUtc });

        builder.HasOne(w => w.Doctor).WithMany().HasForeignKey(w => w.DoctorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(w => w.Patient).WithMany().HasForeignKey(w => w.PatientId).OnDelete(DeleteBehavior.Restrict);
    }
}
