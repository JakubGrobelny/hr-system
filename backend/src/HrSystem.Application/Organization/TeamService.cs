using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Organization;

/// <summary>Teams: everyone can browse them, HR manages them (enforced at the API level).</summary>
public sealed class TeamService(IAppDbContext db, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<TeamDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        return await db.Teams
            .AsNoTracking()
            .OrderBy(t => t.Name)
            .Select(t => new TeamDto(
                t.Id,
                t.Name,
                t.Description,
                db.Employees.Count(e => e.TeamId == t.Id && (e.EmploymentEndDate == null || e.EmploymentEndDate >= today))))
            .ToListAsync(cancellationToken);
    }

    public async Task<TeamDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        return await db.Teams
                   .AsNoTracking()
                   .Where(t => t.Id == id)
                   .Select(t => new TeamDto(
                       t.Id,
                       t.Name,
                       t.Description,
                       db.Employees.Count(e => e.TeamId == t.Id && (e.EmploymentEndDate == null || e.EmploymentEndDate >= today))))
                   .FirstOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException(nameof(Team), id);
    }

    public async Task<TeamDto> CreateAsync(SaveTeamRequest request, CancellationToken cancellationToken)
    {
        var team = new Team(request.Name, request.Description);
        await EnsureNameIsFreeAsync(team.Name, exceptId: null, cancellationToken);

        db.Teams.Add(team);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(team.Id, cancellationToken);
    }

    public async Task<TeamDto> UpdateAsync(Guid id, SaveTeamRequest request, CancellationToken cancellationToken)
    {
        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
                   ?? throw new NotFoundException(nameof(Team), id);

        team.Update(request.Name, request.Description);
        await EnsureNameIsFreeAsync(team.Name, exceptId: id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    /// <summary>A team can be deleted only when no employee (current or former) is assigned to it.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var team = await db.Teams.FirstOrDefaultAsync(t => t.Id == id, cancellationToken)
                   ?? throw new NotFoundException(nameof(Team), id);

        if (await db.Employees.AnyAsync(e => e.TeamId == id, cancellationToken))
        {
            throw new ConflictException("The team cannot be deleted while employees are assigned to it.");
        }

        db.Teams.Remove(team);
        await db.SaveChangesAsync(cancellationToken);
    }

    // The name column uses a case-insensitive collation, so this comparison ignores case too.
    private async Task EnsureNameIsFreeAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Teams.AnyAsync(t => t.Name == name && t.Id != exceptId, cancellationToken))
        {
            throw new ConflictException($"A team named '{name}' already exists.");
        }
    }
}
