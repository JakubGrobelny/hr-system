using System.Diagnostics.CodeAnalysis;
using HrSystem.Domain.Common;

namespace HrSystem.Domain.Organization;

/// <summary>
/// A job position, e.g. "Senior .NET Developer". Positions form a dictionary shared by all teams.
/// </summary>
public sealed class Position : Entity, IAuditableEntity
{
    public const int NameMaxLength = 100;

    // Required by EF Core.
    private Position()
    {
        Name = null!;
    }

    public Position(string name)
    {
        Rename(name);
    }

    /// <summary>Unique, case-insensitively (enforced by the database collation).</summary>
    public string Name { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    [MemberNotNull(nameof(Name))]
    public void Rename(string name)
    {
        Name = Guard.Required(name, nameof(name), NameMaxLength);
    }
}
