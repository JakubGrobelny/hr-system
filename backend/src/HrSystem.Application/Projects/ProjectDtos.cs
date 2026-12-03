using System.ComponentModel.DataAnnotations;
using HrSystem.Application.Common;
using HrSystem.Application.Employees;
using HrSystem.Domain.Projects;

namespace HrSystem.Application.Projects;

/// <param name="ProjectCount">Number of projects of the client, archived ones included.</param>
public sealed record ClientDto(Guid Id, string Name, int ProjectCount);

public sealed record SaveClientRequest(
    [Required, MaxLength(Client.NameMaxLength)] string Name);

/// <summary>A row of the project list.</summary>
/// <param name="MemberCount">Number of assigned employees, former employees included.</param>
/// <param name="IsMember">Whether the signed-in user is assigned to the project.</param>
/// <param name="CanManage">Whether the signed-in user may edit the project (its owner or an administrator).</param>
public sealed record ProjectSummaryDto(
    Guid Id,
    string Name,
    EntityRef Client,
    ProjectStatus Status,
    EntityRef Owner,
    int MemberCount,
    bool IsMember,
    bool CanManage);

/// <summary>Project details with its members, sorted by last name.</summary>
public sealed record ProjectDto(
    Guid Id,
    string Name,
    string? Description,
    EntityRef Client,
    ProjectStatus Status,
    EntityRef Owner,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? ArchivedAt,
    bool IsMember,
    bool CanManage,
    IReadOnlyList<EmployeeDto> Members);

/// <summary>Filters of the project list. Every given filter must match.</summary>
/// <param name="Mine">Only projects the signed-in user owns or is assigned to.</param>
public sealed record ProjectSearchQuery(
    ProjectStatus? Status = null,
    Guid? ClientId = null,
    bool Mine = false);

public sealed record CreateProjectRequest(
    [Required, MaxLength(Project.NameMaxLength)] string Name,
    [MaxLength(Project.DescriptionMaxLength)] string? Description,
    [Required] Guid? ClientId);

/// <param name="OwnerId">The owner can hand the project over to another current employee.</param>
public sealed record UpdateProjectRequest(
    [Required, MaxLength(Project.NameMaxLength)] string Name,
    [MaxLength(Project.DescriptionMaxLength)] string? Description,
    [Required] Guid? ClientId,
    [Required] Guid? OwnerId);

public sealed record ChangeProjectStatusRequest(
    [Required] ProjectStatus? Status);

public sealed record AddProjectMembersRequest(
    [Required, MinLength(1), MaxLength(100)] Guid[] EmployeeIds);
