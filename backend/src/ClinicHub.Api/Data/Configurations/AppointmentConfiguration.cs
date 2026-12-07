using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClinicHub.Api.Data.Configurations;

public class AppointmentConfiguration : IEntityTypeConfiguration<Appointment>
{
    /// <summary>Name of the filtered unique index that guards against double booking.</summary>
    public const string DoubleBookingIndexName = "UX_Appointments_Doctor_StartTime_Active";

    public void Configure(EntityTypeBuilder<Appointment> builder)
    {
        builder.ToTable("Appointments", t =>
            t.HasCheckConstraint("CK_Appointments_TimeRange", "[EndTime] > [StartTime]"));

        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(a => a.Reason).HasMaxLength(500);
        builder.Property(a => a.VisitNotes).HasMaxLength(4000);

        // Last line of defence against double booking: two concurrent requests can both pass the
        // application-level check, but only one row per doctor/start time may be "active".
        // Cancelled appointments are excluded so a freed slot can be booked again.
        builder.HasIndex(a => new { a.DoctorId, a.StartTime })
            .IsUnique()
            .HasFilter("[Status] <> N'Cancelled'")
            .HasDatabaseName(DoubleBookingIndexName);

        builder.HasIndex(a => new { a.PatientId, a.StartTime });
        builder.HasIndex(a => new { a.StartTime, a.Status });

        builder.HasOne(a => a.Doctor)
            .WithMany(d => d.Appointments)
            .HasForeignKey(a => a.DoctorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Appointment>()
            .WithMany()
            .HasForeignKey(a => a.RescheduledFromAppointmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.Patient)
            .WithMany()
            .HasForeignKey(a => a.PatientId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
