using HrSystem.Application.Abstractions;
using HrSystem.Application.Common;
using HrSystem.Application.Common.Exceptions;
using HrSystem.Application.Common.Security;
using HrSystem.Application.Employees;
using HrSystem.Domain.Common;
using HrSystem.Domain.Projects;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Application.Projects;

/// <summary>
/// Projects. Everyone can browse them; managers create them (enforced at the API level) and become
/// their owners. Only the owner, or an administrator, can change a project afterwards. The
/// administrator can step in, e.g. to hand over the project of an owner who has left.
/// </summary>
public sealed class ProjectService(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<ProjectSummaryDto>> SearchAsync(ProjectSearchQuery query, CancellationToken cancellationToken)
    {
        var me = currentUser.EmployeeId;
        var isAdmin = currentUser.IsInRole(Roles.Admin);
        var projects = db.Projects.AsNoTracking();

        if (query.Status is { } status)
        {
            projects = projects.Where(p => p.Status == status);
        }

        if (query.ClientId is { } clientId)
        {
            projects = projects.Where(p => p.ClientId == clientId);
        }

        if (query.Mine)
        {
            projects = projects.Where(p => p.OwnerId == me || p.Members.Any(m => m.EmployeeId == me));
        }

        return await projects
            .OrderBy(p => p.Client!.Name)
            .ThenBy(p => p.Name)
            .Select(p => new ProjectSummaryDto(
                p.Id,
                p.Name,
                new EntityRef(p.Client!.Id, p.Client.Name),
                p.Status,
                new EntityRef(p.Owner!.Id, p.Owner.FirstName + " " + p.Owner.LastName),
                p.Members.Count,
                p.Members.Any(m => m.EmployeeId == me),
                isAdmin || p.OwnerId == me))
            .ToListAsync(cancellationToken);
    }

    public async Task<ProjectDto> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var me = currentUser.EmployeeId;
        var isAdmin = currentUser.IsInRole(Roles.Admin);

        var project = await db.Projects
                          .AsNoTracking()
                          .Where(p => p.Id == id)
                          .Select(p => new
                          {
                              p.Id,
                              p.Name,
                              p.Description,
                              Client = new EntityRef(p.Client!.Id, p.Client.Name),
                              p.Status,
                              Owner = new EntityRef(p.Owner!.Id, p.Owner.FirstName + " " + p.Owner.LastName),
                              p.CreatedAt,
                              p.ClosedAt,
                              p.ArchivedAt,
                              IsMember = p.Members.Any(m => m.EmployeeId == me),
                              CanManage = isAdmin || p.OwnerId == me,
                          })
                          .FirstOrDefaultAsync(cancellationToken)
                      ?? throw new NotFoundException(nameof(Project), id);

        var members = await db.Projects
            .AsNoTracking()
            .Where(p => p.Id == id)
            .SelectMany(p => p.Members)
            .Select(m => m.Employee!)
            .OrderBy(e => e.LastName)
            .ThenBy(e => e.FirstName)
            .Select(EmployeeDto.Projection(timeProvider.GetBusinessToday()))
            .ToListAsync(cancellationToken);

        return new ProjectDto(
            project.Id,
            project.Name,
            project.Description,
            project.Client,
            project.Status,
            project.Owner,
            project.CreatedAt,
            project.ClosedAt,
            project.ArchivedAt,
            project.IsMember,
            project.CanManage,
            members);
    }

    /// <summary>Creates a project owned by the signed-in user.</summary>
    public async Task<ProjectDto> CreateAsync(CreateProjectRequest request, CancellationToken cancellationToken)
    {
        var ownerId = currentUser.EmployeeId
            ?? throw new ForbiddenAccessException("The signed-in user is not linked to an employee profile.");

        var clientId = request.ClientId!.Value;
        await EnsureClientExistsAsync(clientId, cancellationToken);

        var project = new Project(request.Name, request.Description, clientId, ownerId);
        await EnsureNameIsFreeAsync(project.ClientId, project.Name, exceptId: null, cancellationToken);

        db.Projects.Add(project);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(project.Id, cancellationToken);
    }

    public async Task<ProjectDto> UpdateAsync(Guid id, UpdateProjectRequest request, CancellationToken cancellationToken)
    {
        var project = await GetForChangeAsync(id, cancellationToken);

        var clientId = request.ClientId!.Value;
        if (clientId != project.ClientId)
        {
            await EnsureClientExistsAsync(clientId, cancellationToken);
        }

        project.Update(request.Name, request.Description, clientId);

        var ownerId = request.OwnerId!.Value;
        if (ownerId != project.OwnerId)
        {
            await EnsureCurrentEmployeeAsync(ownerId, "owner", cancellationToken);
            project.TransferOwnership(ownerId);
        }

        await EnsureNameIsFreeAsync(project.ClientId, project.Name, exceptId: id, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    /// <summary>Closes, reopens, archives or restores the project (see <see cref="ProjectStatus"/>).</summary>
    public async Task<ProjectDto> ChangeStatusAsync(Guid id, ChangeProjectStatusRequest request, CancellationToken cancellationToken)
    {
        var project = await GetForChangeAsync(id, cancellationToken);
        var target = request.Status!.Value;

        // A restored project counts in name uniqueness again; meanwhile a new project may have taken its name.
        if (project.Status == ProjectStatus.Archived && target == ProjectStatus.Closed)
        {
            await EnsureNameIsFreeAsync(project.ClientId, project.Name, exceptId: id, cancellationToken);
        }

        project.ChangeStatus(target, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    /// <summary>Assigns current employees to the project. Employees who already are members are skipped.</summary>
    public async Task<ProjectDto> AddMembersAsync(Guid id, AddProjectMembersRequest request, CancellationToken cancellationToken)
    {
        var project = await GetForChangeAsync(id, cancellationToken, includeMembers: true);

        var newMemberIds = request.EmployeeIds.Distinct().Where(employeeId => !project.IsMember(employeeId)).ToList();
        foreach (var employeeId in newMemberIds)
        {
            await EnsureCurrentEmployeeAsync(employeeId, "employee", cancellationToken);
        }

        var now = timeProvider.GetUtcNow();
        foreach (var employeeId in newMemberIds)
        {
            project.AddMember(employeeId, now);
        }

        await db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(id, cancellationToken);
    }

    /// <summary>Removes the employee from the project. Their time entries stay.</summary>
    public async Task RemoveMemberAsync(Guid id, Guid employeeId, CancellationToken cancellationToken)
    {
        var project = await GetForChangeAsync(id, cancellationToken, includeMembers: true);

        if (!project.RemoveMember(employeeId))
        {
            throw new NotFoundException(nameof(ProjectMember), employeeId);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Loads the project for a change, which only its owner or an administrator may make.</summary>
    private async Task<Project> GetForChangeAsync(Guid id, CancellationToken cancellationToken, bool includeMembers = false)
    {
        IQueryable<Project> projects = includeMembers ? db.Projects.Include(p => p.Members) : db.Projects;
        var project = await projects.FirstOrDefaultAsync(p => p.Id == id, cancellationToken)
                      ?? throw new NotFoundException(nameof(Project), id);

        if (!currentUser.IsInRole(Roles.Admin) && project.OwnerId != currentUser.EmployeeId)
        {
            throw new ForbiddenAccessException("Only the project owner or an administrator can change the project.");
        }

        return project;
    }

    private async Task EnsureClientExistsAsync(Guid clientId, CancellationToken cancellationToken)
    {
        if (!await db.Clients.AnyAsync(c => c.Id == clientId, cancellationToken))
        {
            throw new DomainException("The selected client does not exist.");
        }
    }

    private async Task EnsureCurrentEmployeeAsync(Guid employeeId, string role, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetBusinessToday();
        var employee = await db.Employees
                           .Where(e => e.Id == employeeId)
                           .Select(e => new { e.EmploymentEndDate })
                           .FirstOrDefaultAsync(cancellationToken)
                       ?? throw new DomainException($"The selected {role} does not exist.");

        if (employee.EmploymentEndDate < today)
        {
            throw new DomainException($"The selected {role} is no longer employed.");
        }
    }

    // The name column uses a case-insensitive collation, so this comparison ignores case too. The
    // partial unique index ix_projects_client_id_name enforces the same rule in the database.
    private async Task EnsureNameIsFreeAsync(Guid clientId, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Projects.AnyAsync(
                p => p.ClientId == clientId && p.Name == name && p.Status != ProjectStatus.Archived && p.Id != exceptId,
                cancellationToken))
        {
            throw new ConflictException($"The client already has a project named '{name}'.");
        }
    }
}
