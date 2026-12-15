using HrSystem.Domain.Absences;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

/// <summary>
/// Besides what is configured here, the AddAbsences migration adds the trigger
/// <c>trg_leave_adjustments_append_only</c>: corrections are never changed or deleted.
/// </summary>
internal sealed class LeaveAdjustmentConfiguration : IEntityTypeConfiguration<LeaveAdjustment>
{
    public void Configure(EntityTypeBuilder<LeaveAdjustment> builder)
    {
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Reason).HasMaxLength(LeaveAdjustment.ReasonMaxLength).IsRequired();

        builder.HasIndex(a => new { a.EmployeeId, a.Year });

        builder.HasOne(a => a.Employee)
            .WithMany()
            .HasForeignKey(a => a.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(a => a.CreatedBy)
            .WithMany()
            .HasForeignKey(a => a.CreatedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_leave_adjustments_minutes", $"minutes <> 0 AND abs(minutes) <= {LeaveAdjustment.MaxMinutes}");
            t.HasCheckConstraint("ck_leave_adjustments_reason", "btrim(reason) <> ''");
        });
    }
}
