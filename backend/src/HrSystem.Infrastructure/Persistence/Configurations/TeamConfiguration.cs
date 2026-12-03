using HrSystem.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

internal sealed class TeamConfiguration : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> builder)
    {
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name)
            .HasMaxLength(Team.NameMaxLength)
            .UseCollation(AppDbContext.CaseInsensitiveCollation)
            .IsRequired();
        builder.Property(t => t.Description).HasMaxLength(Team.DescriptionMaxLength);

        // Unique regardless of case, thanks to the column's collation.
        builder.HasIndex(t => t.Name).IsUnique();

        builder.ToTable(t => t.HasCheckConstraint("ck_teams_name_not_blank", "btrim(name) <> ''"));
    }
}
