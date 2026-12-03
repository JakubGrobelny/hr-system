using HrSystem.Domain.Projects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HrSystem.Infrastructure.Persistence.Configurations;

internal sealed class ClientConfiguration : IEntityTypeConfiguration<Client>
{
    public void Configure(EntityTypeBuilder<Client> builder)
    {
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name)
            .HasMaxLength(Client.NameMaxLength)
            .UseCollation(AppDbContext.CaseInsensitiveCollation)
            .IsRequired();

        // Unique regardless of case, thanks to the column's collation.
        builder.HasIndex(c => c.Name).IsUnique();

        builder.ToTable(t => t.HasCheckConstraint("ck_clients_name_not_blank", "btrim(name) <> ''"));
    }
}
