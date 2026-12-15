using HrSystem.Domain.Approvals;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

/// <summary>
/// Besides what is configured here, the AddDeputies migration adds the exclusion constraint
/// <c>ex_deputy_assignments_no_overlap</c> (a principal has one deputy at a time) and the trigger
/// <c>trg_deputy_assignments_check</c> (assignments are only ever revoked, never changed or deleted).
/// </summary>
internal sealed class DeputyAssignmentConfiguration : IEntityTypeConfiguration<DeputyAssignment>
{
    public void Configure(EntityTypeBuilder<DeputyAssignment> builder)
    {
        builder.HasKey(d => d.Id);

        builder.HasOne(d => d.Principal)
            .WithMany()
            .HasForeignKey(d => d.PrincipalId)
            .OnDelete(DeleteBehavior.Restrict);

        // Approval rights look up the assignments of the signed-in deputy.
        builder.HasOne(d => d.Deputy)
            .WithMany()
            .HasForeignKey(d => d.DeputyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.CreatedBy)
            .WithMany()
            .HasForeignKey(d => d.CreatedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.RevokedBy)
            .WithMany()
            .HasForeignKey(d => d.RevokedById)
            .OnDelete(DeleteBehavior.Restrict);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_deputy_assignments_not_self", "deputy_id <> principal_id");
            t.HasCheckConstraint("ck_deputy_assignments_period", "start_date <= end_date");
            t.HasCheckConstraint("ck_deputy_assignments_revocation", "(revoked_at IS NULL) = (revoked_by_id IS NULL)");
        });
    }
}
