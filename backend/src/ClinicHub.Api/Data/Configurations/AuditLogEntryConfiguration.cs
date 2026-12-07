using ClinicHub.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClinicHub.Api.Data.Configurations;

public class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("AuditLog");
        builder.Property(a => a.UserRole).HasMaxLength(20);
        builder.Property(a => a.Action).HasMaxLength(60).IsRequired();
        builder.Property(a => a.EntityType).HasMaxLength(60).IsRequired();
        builder.Property(a => a.EntityId).HasMaxLength(60);
        builder.Property(a => a.Details).HasMaxLength(500);
        builder.Property(a => a.CorrelationId).HasMaxLength(64);

        // The admin view pages newest-first, optionally filtered by user or action.
        builder.HasIndex(a => a.OccurredAtUtc);
        builder.HasIndex(a => new { a.UserId, a.OccurredAtUtc });
        builder.HasIndex(a => new { a.Action, a.OccurredAtUtc });
    }
}
