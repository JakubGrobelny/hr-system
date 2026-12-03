using System.Diagnostics.CodeAnalysis;
using HrSystem.Domain.Common;
using HrSystem.Domain.Employees;

namespace HrSystem.Domain.Projects;

/// <summary>
/// A client project that employees register their working time in. The system does not manage
/// tasks or progress; a project only groups time entries for reporting.
/// </summary>
public sealed class Project : Entity, IAuditableEntity
{
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 2000;

    private readonly List<ProjectMember> _members = [];

    // Required by EF Core.
    private Project()
    {
        Name = null!;
    }

    public Project(string name, string? description, Guid clientId, Guid ownerId)
    {
        Update(name, description, clientId);
        OwnerId = ownerId;
        Status = ProjectStatus.Active;
    }

    /// <summary>
    /// Unique per client among projects that are not archived, case-insensitively (enforced by a
    /// partial unique index).
    /// </summary>
    public string Name { get; private set; }

    public string? Description { get; private set; }

    public Guid ClientId { get; private set; }

    public Client? Client { get; private set; }

    /// <summary>The employee who manages the project: initially the person who created it.</summary>
    public Guid OwnerId { get; private set; }

    public Employee? Owner { get; private set; }

    public ProjectStatus Status { get; private set; }

    /// <summary>When work on the project ended; set unless the project is active.</summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>When the project was archived; set only for archived projects.</summary>
    public DateTimeOffset? ArchivedAt { get; private set; }

    public IReadOnlyCollection<ProjectMember> Members => _members;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    [MemberNotNull(nameof(Name))]
    public void Update(string name, string? description, Guid clientId)
    {
        EnsureNotArchived();
        Name = Guard.Required(name, nameof(name), NameMaxLength);
        Description = Guard.Optional(description, nameof(description), DescriptionMaxLength);
        ClientId = clientId;
    }

    public void TransferOwnership(Guid ownerId)
    {
        EnsureNotArchived();
        OwnerId = ownerId;
    }

    public bool IsMember(Guid employeeId) => _members.Exists(m => m.EmployeeId == employeeId);

    /// <summary>Adds the employee to the project; returns false if they already are a member.</summary>
    public bool AddMember(Guid employeeId, DateTimeOffset now)
    {
        EnsureNotArchived();
        if (IsMember(employeeId))
        {
            return false;
        }

        _members.Add(new ProjectMember(Id, employeeId, now));
        return true;
    }

    /// <summary>Removes the employee from the project; returns false if they were not a member.</summary>
    public bool RemoveMember(Guid employeeId)
    {
        EnsureNotArchived();
        return _members.RemoveAll(m => m.EmployeeId == employeeId) > 0;
    }

    /// <summary>Moves the project to <paramref name="target"/>, if the lifecycle allows it.</summary>
    public void ChangeStatus(ProjectStatus target, DateTimeOffset now)
    {
        switch (Status, target)
        {
            case (ProjectStatus.Active, ProjectStatus.Closed):
                ClosedAt = now;
                break;
            case (ProjectStatus.Closed, ProjectStatus.Active):
                ClosedAt = null;
                break;
            case (ProjectStatus.Active or ProjectStatus.Closed, ProjectStatus.Archived):
                ClosedAt ??= now;
                ArchivedAt = now;
                break;
            case (ProjectStatus.Archived, ProjectStatus.Closed):
                ArchivedAt = null;
                break;
            default:
                throw new DomainException($"A project cannot change status from {Status} to {target}.");
        }

        Status = target;
    }

    private void EnsureNotArchived()
    {
        if (Status == ProjectStatus.Archived)
        {
            throw new DomainException("An archived project cannot be changed. Restore it first.");
        }
    }
}
