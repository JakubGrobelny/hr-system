using HrSystem.Application.Abstractions;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Projects;

/// <summary>Clients: everyone can browse them, managers maintain them (enforced at the API level).</summary>
public sealed class ClientService(IAppDbContext db)
{
    public async Task<IReadOnlyList<ClientDto>> GetAllAsync(CancellationToken cancellationToken)
    {
        return await db.Clients
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .Select(c => new ClientDto(c.Id, c.Name, db.Projects.Count(p => p.ClientId == c.Id)))
            .ToListAsync(cancellationToken);
    }

    public async Task<ClientDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        return await db.Clients
                   .AsNoTracking()
                   .Where(c => c.Id == id)
                   .Select(c => new ClientDto(c.Id, c.Name, db.Projects.Count(p => p.ClientId == c.Id)))
                   .FirstOrDefaultAsync(cancellationToken)
               ?? throw new NotFoundException(nameof(Client), id);
    }

    public async Task<ClientDto> CreateAsync(SaveClientRequest request, CancellationToken cancellationToken)
    {
        var client = new Client(request.Name);
        await EnsureNameIsFreeAsync(client.Name, exceptId: null, cancellationToken);

        db.Clients.Add(client);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(client.Id, cancellationToken);
    }

    public async Task<ClientDto> UpdateAsync(Guid id, SaveClientRequest request, CancellationToken cancellationToken)
    {
        var client = await db.Clients.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                     ?? throw new NotFoundException(nameof(Client), id);

        client.Rename(request.Name);
        await EnsureNameIsFreeAsync(client.Name, exceptId: id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    /// <summary>A client can be deleted only when it has no projects, archived ones included.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var client = await db.Clients.FirstOrDefaultAsync(c => c.Id == id, cancellationToken)
                     ?? throw new NotFoundException(nameof(Client), id);

        if (await db.Projects.AnyAsync(p => p.ClientId == id, cancellationToken))
        {
            throw new ConflictException("The client cannot be deleted while it has projects.");
        }

        db.Clients.Remove(client);
        await db.SaveChangesAsync(cancellationToken);
    }

    // The name column uses a case-insensitive collation, so this comparison ignores case too.
    private async Task EnsureNameIsFreeAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Clients.AnyAsync(c => c.Name == name && c.Id != exceptId, cancellationToken))
        {
            throw new ConflictException($"A client named '{name}' already exists.");
        }
    }
}
