using HrSystem.Domain.Absences;
using HrSystem.Domain.Employees;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

/// <summary>
/// Besides what is configured here, the AddAbsences migration adds the exclusion constraint
/// <c>ex_absence_requests_no_overlap</c> and the trigger <c>trg_absence_requests_check</c> (allowed
/// status changes, fixed type, period and working time, closed settlement periods; AddPartTime
/// redefines its function).
/// </summary>
internal sealed class AbsenceRequestConfiguration : IEntityTypeConfiguration<AbsenceRequest>
{
    public void Configure(EntityTypeBuilder<AbsenceRequest> builder)
    {
        builder.HasKey(r => r.Id);

        // The type and status columns have the PostgreSQL enum types absence_type and
        // absence_request_status (MapEnum in DependencyInjection).
        builder.Property(r => r.Comment).HasMaxLength(AbsenceRequest.CommentMaxLength);
        builder.Property(r => r.DecisionComment).HasMaxLength(AbsenceRequest.CommentMaxLength);

        // An employee's requests are listed and summed up by year.
        builder.HasIndex(r => new { r.EmployeeId, r.StartDate });

        // Approvers list the requests waiting for a decision.
        builder.HasIndex(r => r.EmployeeId, "ix_absence_requests_pending")
            .HasFilter("status = 'pending'")
            .HasDatabaseName("ix_absence_requests_pending");

        builder.HasOne(r => r.Employee)
            .WithMany()
            .HasForeignKey(r => r.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.DecidedBy)
            .WithMany()
            .HasForeignKey(r => r.DecidedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Ignore(r => r.IsActive);

        builder.ToTable(t =>
        {
            // A year's leave is settled separately, so a request lies within one calendar year.
            t.HasCheckConstraint(
                "ck_absence_requests_period",
                "start_date <= end_date AND extract(year FROM start_date) = extract(year FROM end_date)");

            t.HasCheckConstraint("ck_absence_requests_working_days", "working_days BETWEEN 1 AND end_date - start_date + 1");

            // The same working time, at most 8 hours, on each of the days (greatest() only keeps a row
            // without working days from failing on a division by zero; the check above rejects it).
            t.HasCheckConstraint(
                "ck_absence_requests_working_minutes",
                $"working_minutes BETWEEN working_days AND working_days * {Employee.MinutesPerFullDay} AND working_minutes % greatest(working_days, 1) = 0");

            // The decision columns have to match the status: none while pending, decider and time once
            // decided, a comment exactly when rejected, and a cancelled request keeps its approval.
            t.HasCheckConstraint(
                "ck_absence_requests_decision",
                """
                (status = 'pending' AND decided_at IS NULL AND decided_by_id IS NULL
                    AND decision_comment IS NULL AND cancelled_at IS NULL)
                OR (status = 'approved' AND decided_at IS NOT NULL AND decided_by_id IS NOT NULL
                    AND decision_comment IS NULL AND cancelled_at IS NULL)
                OR (status = 'rejected' AND decided_at IS NOT NULL AND decided_by_id IS NOT NULL
                    AND decision_comment IS NOT NULL AND btrim(decision_comment) <> '' AND cancelled_at IS NULL)
                OR (status = 'cancelled' AND cancelled_at IS NOT NULL AND decision_comment IS NULL
                    AND (decided_at IS NULL) = (decided_by_id IS NULL))
                """);

            t.HasCheckConstraint("ck_absence_requests_not_own_decision", "decided_by_id <> employee_id");
        });
    }
}
