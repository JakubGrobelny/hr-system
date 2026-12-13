using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

/// <summary>
/// Besides what is configured here, the AddTimesheets migration adds the triggers
/// <c>trg_timesheets_workflow</c> (allowed status changes, no running timer, lock against
/// concurrent entry changes), <c>trg_timesheets_history</c> and, on time entries,
/// <c>trg_time_entries_timesheet_lock</c>.
/// </summary>
internal sealed class TimesheetConfiguration : IEntityTypeConfiguration<Timesheet>
{
    public void Configure(EntityTypeBuilder<Timesheet> builder)
    {
        builder.HasKey(t => t.Id);

        // The status column has the PostgreSQL enum type timesheet_status (MapEnum in DependencyInjection).
        builder.Property(t => t.DecisionComment).HasMaxLength(Timesheet.CommentMaxLength);

        // One timesheet per employee and week; it also serves the employee's lookups.
        builder.HasIndex(t => new { t.EmployeeId, t.WeekStart }).IsUnique();

        // Approvers list the timesheets waiting for a decision.
        builder.HasIndex(t => t.EmployeeId, "ix_timesheets_submitted")
            .HasFilter("status = 'submitted'")
            .HasDatabaseName("ix_timesheets_submitted");

        builder.HasOne(t => t.Employee)
            .WithMany()
            .HasForeignKey(t => t.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(t => t.DecidedBy)
            .WithMany()
            .HasForeignKey(t => t.DecidedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_timesheets_week_start_monday", "extract(isodow FROM week_start) = 1");

            // The decision columns have to match the status: none while submitted, decider and time
            // once decided, and a comment exactly when rejected.
            t.HasCheckConstraint(
                "ck_timesheets_decision",
                """
                (status = 'submitted' AND decided_at IS NULL AND decided_by_id IS NULL AND decision_comment IS NULL)
                OR (status = 'approved' AND decided_at IS NOT NULL AND decided_by_id IS NOT NULL AND decision_comment IS NULL)
                OR (status = 'rejected' AND decided_at IS NOT NULL AND decided_by_id IS NOT NULL
                    AND decision_comment IS NOT NULL AND btrim(decision_comment) <> '')
                """);

            t.HasCheckConstraint("ck_timesheets_not_own_decision", "decided_by_id <> employee_id");
        });
    }
}
