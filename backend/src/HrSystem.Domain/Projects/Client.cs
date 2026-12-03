using System.Diagnostics.CodeAnalysis;
using HrSystem.Domain.Common;

namespace HrSystem.Domain.Projects;

/// <summary>A customer for whom projects are carried out.</summary>
public sealed class Client : Entity, IAuditableEntity
{
    public const int NameMaxLength = 200;

    // Required by EF Core.
    private Client()
    {
        Name = null!;
    }

    public Client(string name)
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
