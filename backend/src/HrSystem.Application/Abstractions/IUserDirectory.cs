namespace HrSystem.Application.Abstractions;

/// <summary>Lookups of user accounts, which live in ASP.NET Core Identity (Infrastructure).</summary>
public interface IUserDirectory
{
    /// <summary>Employee profiles of the user accounts that have <paramref name="role"/>.</summary>
    Task<IReadOnlyList<Guid>> GetEmployeeIdsInRoleAsync(string role, CancellationToken cancellationToken);
}
