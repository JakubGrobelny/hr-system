using HrSystem.Domain.Employees;

namespace HrSystem.Domain.Projects;

/// <summary>Assignment of an employee to a project; only members can register time in it.</summary>
public sealed class ProjectMember
{
    // Required by EF Core.
    private ProjectMember()
    {
    }

    internal ProjectMember(Guid projectId, Guid employeeId, DateTimeOffset addedAt)
    {
        ProjectId = projectId;
        EmployeeId = employeeId;
        AddedAt = addedAt;
    }

    public Guid ProjectId { get; private init; }

    public Guid EmployeeId { get; private init; }

    public Employee? Employee { get; private set; }

    public DateTimeOffset AddedAt { get; private init; }
}
