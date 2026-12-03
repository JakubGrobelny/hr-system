using System.Diagnostics.CodeAnalysis;
using HrSystem.Domain.Common;

namespace HrSystem.Domain.Organization;

/// <summary>
/// A team in the organization, e.g. "Backend" or "Kadry". An employee belongs to at most one team.
/// </summary>
public sealed class Team : Entity, IAuditableEntity
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;

    // Required by EF Core.
    private Team()
    {
        Name = null!;
    }

    public Team(string name, string? description)
    {
        Update(name, description);
    }

    /// <summary>Unique, case-insensitively (enforced by the database collation).</summary>
    public string Name { get; private set; }

    public string? Description { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    [MemberNotNull(nameof(Name))]
    public void Update(string name, string? description)
    {
        Name = Guard.Required(name, nameof(name), NameMaxLength);
        Description = Guard.Optional(description, nameof(description), DescriptionMaxLength);
    }
}
