using System.ComponentModel.DataAnnotations;
using HrSystem.Domain.Organization;

namespace HrSystem.Application.Organization;

/// <param name="MemberCount">Number of current (not former) employees in the team.</param>
public sealed record TeamDto(Guid Id, string Name, string? Description, int MemberCount);

/// <param name="EmployeeCount">Number of current (not former) employees in the position.</param>
public sealed record PositionDto(Guid Id, string Name, int EmployeeCount);

public sealed record SaveTeamRequest(
    [Required, MaxLength(Team.NameMaxLength)] string Name,
    [MaxLength(Team.DescriptionMaxLength)] string? Description);

public sealed record SavePositionRequest(
    [Required, MaxLength(Position.NameMaxLength)] string Name);
