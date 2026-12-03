using HrSystem.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

internal sealed class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name)
            .HasMaxLength(Project.NameMaxLength)
            .UseCollation(AppDbContext.CaseInsensitiveCollation)
            .IsRequired();
        builder.Property(p => p.Description).HasMaxLength(Project.DescriptionMaxLength);

        // The status column has the PostgreSQL enum type project_status (registered with
        // MapEnum in DependencyInjection), so the database accepts only the defined values.

        // Partial unique index: a client cannot have two non-archived projects with the same name
        // (regardless of case). Archived projects are left out, so their names can be reused.
        builder.HasIndex(p => new { p.ClientId, p.Name })
            .IsUnique()
            .HasFilter("status <> 'archived'");
        builder.HasIndex(p => p.Status);

        // Clients and owners cannot be deleted while projects reference them.
        builder.HasOne(p => p.Client)
            .WithMany()
            .HasForeignKey(p => p.ClientId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(p => p.Owner)
            .WithMany()
            .HasForeignKey(p => p.OwnerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(p => p.Members)
            .WithOne()
            .HasForeignKey(m => m.ProjectId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_projects_name_not_blank", "btrim(name) <> ''");

            // The timestamps have to match the status: an active project has neither, a closed one
            // has only closed_at, an archived one has both. (IS NOT NULL is spelled out, because a
            // CHECK whose expression evaluates to NULL passes.)
            t.HasCheckConstraint(
                "ck_projects_status_dates",
                """
                (status = 'active' AND closed_at IS NULL AND archived_at IS NULL)
                OR (status = 'closed' AND closed_at IS NOT NULL AND archived_at IS NULL)
                OR (status = 'archived' AND closed_at IS NOT NULL AND archived_at IS NOT NULL AND archived_at >= closed_at)
                """);
        });
    }
}
