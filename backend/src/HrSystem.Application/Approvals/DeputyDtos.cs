using System.ComponentModel.DataAnnotations;
using HrSystem.Application.Common;
using HrSystem.Domain.Approvals;

namespace HrSystem.Application.Approvals;

/// <summary>A deputy standing in for a principal in a period.</summary>
/// <param name="Principal">The employee the deputy stands in for.</param>
/// <param name="EndDate">The last day, inclusive.</param>
/// <param name="CreatedBy">The principal, or the HR employee who assigned the deputy.</param>
/// <param name="CanRevoke">Whether the signed-in user can revoke it now: the principal or HR, until it ends.</param>
public sealed record DeputyAssignmentDto(
    Guid Id,
    EntityRef Principal,
    EntityRef Deputy,
    DateOnly StartDate,
    DateOnly EndDate,
    DeputyAssignmentStatus Status,
    EntityRef CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset? RevokedAt,
    EntityRef? RevokedBy,
    bool CanRevoke);

/// <summary>The signed-in user's current and upcoming deputy assignments.</summary>
/// <param name="CanAssign">Whether the user has direct reports, i.e. a deputy would decide on something.</param>
/// <param name="AsPrincipal">Deputies standing in for the user, oldest first.</param>
/// <param name="AsDeputy">People the user stands in for.</param>
public sealed record MyDeputiesDto(
    bool CanAssign,
    IReadOnlyList<DeputyAssignmentDto> AsPrincipal,
    IReadOnlyList<DeputyAssignmentDto> AsDeputy);

/// <param name="PrincipalId">Whom the deputy stands in for; the signed-in user if omitted. Only HR may name someone else.</param>
public sealed record CreateDeputyAssignmentRequest(
    Guid? PrincipalId,
    [Required] Guid? DeputyId,
    [Required] DateOnly? StartDate,
    [Required] DateOnly? EndDate);
