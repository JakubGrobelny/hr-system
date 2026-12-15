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

        builder.HasOne(n => n.AbsenceRequest)
            .WithMany()
            .HasForeignKey(n => n.AbsenceRequestId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(n => n.DeputyAssignment)
            .WithMany()
            .HasForeignKey(n => n.DeputyAssignmentId)
            .OnDelete(DeleteBehavior.Cascade);

        // Each type references the record it is about, and only that one. The type is compared as
        // text: the migrations that add notification types (AddAbsences, AddDeputies) create this
        // constraint in the same transaction, and PostgreSQL does not let it use new enum values there.
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_notifications_subject",
            """
            (type::text IN ('timesheet_submitted', 'timesheet_approved', 'timesheet_rejected')) = (timesheet_id IS NOT NULL)
            AND (type::text IN ('absence_requested', 'absence_approved', 'absence_rejected', 'absence_cancelled'))
                = (absence_request_id IS NOT NULL)
            AND (type::text IN ('deputy_assigned', 'deputy_revoked')) = (deputy_assignment_id IS NOT NULL)
            """));
    }
}
