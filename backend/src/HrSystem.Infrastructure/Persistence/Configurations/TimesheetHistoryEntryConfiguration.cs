using HrSystem.Domain.TimeTracking;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

/// <summary>Rows are inserted by the trigger <c>trg_timesheets_history</c> (AddTimesheets migration).</summary>
internal sealed class TimesheetHistoryEntryConfiguration : IEntityTypeConfiguration<TimesheetHistoryEntry>
{
    public void Configure(EntityTypeBuilder<TimesheetHistoryEntry> builder)
    {
        builder.ToTable("timesheet_history");

        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).UseIdentityAlwaysColumn();

        builder.Property(h => h.Comment).HasMaxLength(Timesheet.CommentMaxLength);

        builder.HasIndex(h => new { h.TimesheetId, h.ChangedAt });

        builder.HasOne<Timesheet>()
            .WithMany()
            .HasForeignKey(h => h.TimesheetId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(h => h.ChangedBy)
            .WithMany()
            .HasForeignKey(h => h.ChangedById)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
