using HrSystem.Domain.SettlementPeriods;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

/// <summary>
/// Besides what is configured here, the AddSettlementPeriods migration adds the exclusion constraint
/// <c>ex_closed_periods_no_overlap</c> and the triggers <c>trg_closed_periods_check</c> (closing
/// is final, and refused while a timer or a timesheet of the period is unfinished),
/// <c>trg_time_entries_closed_period</c> and the closed-period check in <c>trg_timesheets_workflow</c>.
/// </summary>
internal sealed class ClosedPeriodConfiguration : IEntityTypeConfiguration<ClosedPeriod>
{
    public void Configure(EntityTypeBuilder<ClosedPeriod> builder)
    {
        builder.HasKey(p => p.Id);

        builder.HasOne(p => p.ClosedBy)
            .WithMany()
            .HasForeignKey(p => p.ClosedById)
            .OnDelete(DeleteBehavior.Restrict);

        // A settlement period is a calendar month.
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_closed_periods_calendar_month",
            "extract(day FROM start_date) = 1 AND end_date = (start_date + interval '1 month' - interval '1 day')::date"));
    }
}
