using HrSystem.Domain.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

internal sealed class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.HasKey(n => n.Id);

        // The type column has the PostgreSQL enum type notification_type (MapEnum in DependencyInjection).

        // A user's notifications are listed newest first, and the unread ones are counted.
        builder.HasIndex(n => new { n.RecipientId, n.CreatedAt }).IsDescending(false, true);
        builder.HasIndex(n => n.RecipientId, "ix_notifications_unread")
            .HasFilter("read_at IS NULL")
            .HasDatabaseName("ix_notifications_unread");

        builder.HasOne(n => n.Recipient)
            .WithMany()
            .HasForeignKey(n => n.RecipientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(n => n.Actor)
            .WithMany()
            .HasForeignKey(n => n.ActorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(n => n.Timesheet)
            .WithMany()
            .HasForeignKey(n => n.TimesheetId)
            .OnDelete(DeleteBehavior.Cascade);

        // Each type references the record it is about, and only that one.
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_notifications_subject",
            "(type IN ('timesheet_submitted', 'timesheet_approved', 'timesheet_rejected')) = (timesheet_id IS NOT NULL)"));
    }
}
