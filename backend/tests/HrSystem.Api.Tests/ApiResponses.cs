namespace HrSystem.Api.Tests;

// Minimal copies of API response shapes, kept independent from the production types
// so that the tests detect accidental changes in the public contract.
internal sealed record CurrentUser(Guid Id, string Email, Guid EmployeeId, string FirstName, string LastName, string[] Roles);

internal sealed record Ref(Guid Id, string Name);

internal sealed record Employee(
    Guid Id, string FirstName, string LastName, string Email, bool IsActive, Ref? Team, Ref? Position, Ref? Manager);

internal sealed record EmployeeRecord(
    Guid Id,
    string FirstName,
    string LastName,
    string Email,
    bool IsActive,
    Ref? Team,
    Ref? Position,
    Ref? Manager,
    DateOnly HireDate,
    DateOnly? EmploymentEndDate);

internal sealed record Team(Guid Id, string Name, string? Description, int MemberCount);

internal sealed record Position(Guid Id, string Name, int EmployeeCount);

internal sealed record Client(Guid Id, string Name, int ProjectCount);

internal sealed record ProjectSummary(
    Guid Id, string Name, Ref Client, string Status, Ref Owner, int MemberCount, bool IsMember, bool CanManage);

internal sealed record Project(
    Guid Id,
    string Name,
    string? Description,
    Ref Client,
    string Status,
    Ref Owner,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt,
    DateTimeOffset? ArchivedAt,
    bool IsMember,
    bool CanManage,
    Employee[] Members);

internal sealed record TimeTrackingProject(Guid Id, string Name, Ref Client);

internal sealed record TimeEntry(
    Guid Id,
    Ref Project,
    Ref Client,
    string Description,
    DateOnly Date,
    TimeOnly StartTime,
    TimeOnly? EndTime,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    int? DurationSeconds,
    bool IsEditable,
    bool IsRunning);

internal sealed record UserSummary(Guid Id, string Email, Guid EmployeeId, string FullName, string[] Roles, bool IsLockedOut);

internal sealed record Problem(string? Title, int? Status, string? Detail);
