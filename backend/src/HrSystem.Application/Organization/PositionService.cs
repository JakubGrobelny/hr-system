using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Organization;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Organization;

/// <summary>Job positions: everyone can browse them, HR manages them (enforced at the API level).</summary>
public sealed class PositionService(IAppDbContext db, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<PositionDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        return await db.Positions
            .AsNoTracking()
            .OrderBy(p => p.Name)
            .Select(p => new PositionDto(
                p.Id,
                p.Name,
                db.Employees.Count(e => e.PositionId == p.Id && (e.EmploymentEndDate == null || e.EmploymentEndDate >= today))))
            .ToListAsync(cancellationToken);
    }

    public async Task<PositionDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        return await db.Positions
                   .AsNoTracking()
                   .Where(p => p.Id == id)
                   .Select(p => new PositionDto(
                       p.Id,
                       p.Name,
                       db.Employees.Count(e => e.PositionId == p.Id && (e.EmploymentEndDate == null || e.EmploymentEndDate >= today))))
                   .FirstOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException(nameof(Position), id);
    }

    public async Task<PositionDto> CreateAsync(SavePositionRequest request, CancellationToken cancellationToken)
    {
        var position = new Position(request.Name);
        await EnsureNameIsFreeAsync(position.Name, exceptId: null, cancellationToken);

        db.Positions.Add(position);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(position.Id, cancellationToken);
    }

    public async Task<PositionDto> UpdateAsync(Guid id, SavePositionRequest request, CancellationToken cancellationToken)
    {
        var position = await db.Positions.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
                       ?? throw new NotFoundException(nameof(Position), id);

        position.Rename(request.Name);
        await EnsureNameIsFreeAsync(position.Name, exceptId: id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    /// <summary>A position can be deleted only when no employee (current or former) holds it.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var position = await db.Positions.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
                       ?? throw new NotFoundException(nameof(Position), id);

        if (await db.Employees.AnyAsync(e => e.PositionId == id, cancellationToken))
        {
            throw new ConflictException("The position cannot be deleted while employees hold it.");
        }

        db.Positions.Remove(position);
        await db.SaveChangesAsync(cancellationToken);
    }

    // The name column uses a case-insensitive collation, so this comparison ignores case too.
    private async Task EnsureNameIsFreeAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Positions.AnyAsync(p => p.Name == name && p.Id != exceptId, cancellationToken))
        {
            throw new ConflictException($"A position named '{name}' already exists.");
        }
    }
}
