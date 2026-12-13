using HrSystem.Application.Abstractions;
using HrSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HrSystem.Infrastructure.Identity;

public sealed class UserDirectory(AppDbContext db) : IUserDirectory
{
    public async Task<IReadOnlyList<Guid>> GetEmployeeIdsInRoleAsync(string role, CancellationToken cancellationToken) =>
        await (from user in db.Users
               join userRole in db.UserRoles on user.Id equals userRole.UserId
               join identityRole in db.Roles on userRole.RoleId equals identityRole.Id
               where identityRole.Name == role
               select user.EmployeeId)
            .ToListAsync(cancellationToken);
}
