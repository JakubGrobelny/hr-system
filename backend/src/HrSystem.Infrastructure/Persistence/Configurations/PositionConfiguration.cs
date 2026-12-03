using HrSystem.Domain.Organization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

internal sealed class PositionConfiguration : IEntityTypeConfiguration<Position>
{
    public void Configure(EntityTypeBuilder<Position> builder)
    {
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Name)
            .HasMaxLength(Position.NameMaxLength)
            .UseCollation(AppDbContext.CaseInsensitiveCollation)
            .IsRequired();

        // Unique regardless of case, thanks to the column's collation.
        builder.HasIndex(p => p.Name).IsUnique();

        builder.ToTable(t => t.HasCheckConstraint("ck_positions_name_not_blank", "btrim(name) <> ''"));
    }
}
