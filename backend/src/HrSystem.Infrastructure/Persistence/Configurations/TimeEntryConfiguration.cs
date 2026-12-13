using HrSystem.Application.Common;
using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

/// <summary>
/// Besides what is configured here, the AddTimeTracking migration adds rules EF Core cannot express:
/// the exclusion constraint <c>ex_time_entries_no_overlap</c> and the trigger
/// <c>trg_time_entries_project_rules</c>. AddTimesheets adds the trigger
/// <c>trg_time_entries_timesheet_lock</c> and the view <c>weekly_work_time</c>.
/// </summary>
internal sealed class TimeEntryConfiguration : IEntityTypeConfiguration<TimeEntry>
{
    /// <summary>SQL for the business day of an instant column, e.g. <c>started_at</c>.</summary>
    private static string BusinessDate(string instant) => $"(({instant}) AT TIME ZONE '{BusinessTime.TimeZoneId}')::date";

    public void Configure(EntityTypeBuilder<TimeEntry> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Description).HasMaxLength(TimeEntry.DescriptionMaxLength).IsRequired();

        // AT TIME ZONE with a constant zone is immutable, so it can be used in a stored generated column.
        builder.Property(e => e.WorkDate).HasComputedColumnSql(BusinessDate("started_at"), stored: true);

        // An employee's entries are read by week; the running timer is looked up on its own.
        builder.HasIndex(e => new { e.EmployeeId, e.WorkDate });
        builder.HasIndex(e => e.EmployeeId, "ix_time_entries_running")
            .HasFilter("ended_at IS NULL")
            .HasDatabaseName("ix_time_entries_running");

        builder.HasOne(e => e.Employee)
            .WithMany()
            .HasForeignKey(e => e.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Project)
            .WithMany()
            .HasForeignKey(e => e.ProjectId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_time_entries_description_not_blank", "btrim(description) <> ''");
            t.HasCheckConstraint("ck_time_entries_period", "ended_at IS NULL OR ended_at > started_at");

            // The last moment of the entry falls on the same business day as its start, so an entry
            // can end at midnight but not continue past it.
            t.HasCheckConstraint(
                "ck_time_entries_single_day",
                $"ended_at IS NULL OR {BusinessDate("ended_at - interval '1 microsecond'")} = {BusinessDate("started_at")}");
        });
    }
}
