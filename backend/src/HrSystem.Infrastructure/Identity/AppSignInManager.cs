using System.Security.Claims;
using HrSystem.Application.Common;
using HrSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HrSystem.Infrastructure.Identity;

/// <summary>
/// Only employees can use the system: an account whose employee's employment has ended (the day
/// after <c>EmploymentEndDate</c>) cannot sign in, and its open sessions end the next time the
/// authentication cookie is validated (see <see cref="SecurityStampValidatorOptions.ValidationInterval"/>).
/// </summary>
public sealed class AppSignInManager(
    UserManager<ApplicationUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<ApplicationUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<ApplicationUser> confirmation,
    AppDbContext db,
    TimeProvider timeProvider)
    : SignInManager<ApplicationUser>(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    /// <summary>Whether the user's employee is employed today, so the account may be used.</summary>
    public Task<bool> IsEmployedAsync(ApplicationUser user, CancellationToken cancellationToken = default)
    {
        var today = timeProvider.GetBusinessToday();
        return db.Employees.AnyAsync(
            e => e.Id == user.EmployeeId && (e.EmploymentEndDate == null || e.EmploymentEndDate >= today),
            cancellationToken);
    }

    /// <summary>Also rejects the session of a user who is no longer employed.</summary>
    public override async Task<ApplicationUser?> ValidateSecurityStampAsync(ClaimsPrincipal? principal)
    {
        var user = await base.ValidateSecurityStampAsync(principal);
        return user is not null && await IsEmployedAsync(user) ? user : null;
    }
}
