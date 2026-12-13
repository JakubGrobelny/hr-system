using System.Diagnostics.CodeAnalysis;
using HrSystem.Domain.Common;
using HrSystem.Domain.Organization;

namespace HrSystem.Domain.Employees;

/// <summary>
/// Employee profile. Every user account is linked to exactly one employee, but an employee
/// does not need an account. The profile holds the employee's place in the organization
/// (team, position, direct manager) and the employment period.
/// </summary>
public sealed class Employee : Entity, IAuditableEntity
{
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 256;

    /// <summary>The longest prior seniority that can be entered: 50 years.</summary>
    public const int MaxPriorSeniorityMonths = 600;

    // Required by EF Core.
    private Employee()
    {
        FirstName = null!;
        LastName = null!;
        Email = null!;
    }

    public Employee(string firstName, string lastName, string email, DateOnly hireDate)
    {
        Rename(firstName, lastName);
        Email = NormalizeEmail(email);
        HireDate = hireDate;
    }

    public string FirstName { get; private set; }

    public string LastName { get; private set; }

    /// <summary>Work e-mail, also the login of the linked user account. Stored in lower case.</summary>
    public string Email { get; private set; }

    /// <summary>First day of employment.</summary>
    public DateOnly HireDate { get; private set; }

    /// <summary>Last day of employment; null while the employment has not ended.</summary>
    public DateOnly? EmploymentEndDate { get; private set; }

    /// <summary>
    /// Months of earlier work and education that count towards seniority, as of the hire date
    /// (art. 155 of the Labour Code). Seniority decides whether the annual leave is 20 or 26 days.
    /// </summary>
    public int PriorSeniorityMonths { get; private set; }

    /// <summary>
    /// Whether this is the employee's first job: then, in the year they were hired, the annual leave
    /// accrues after each month of work (art. 153 §1).
    /// </summary>
    public bool IsFirstJob { get; private set; }

    public Guid? TeamId { get; private set; }

    public Team? Team { get; private set; }

    public Guid? PositionId { get; private set; }

    public Position? Position { get; private set; }

    /// <summary>
    /// Direct manager. Approval rights (timesheets, absence requests) follow this relationship,
    /// not the Manager role. The database rejects cycles in the reporting chain.
    /// </summary>
    public Guid? ManagerId { get; private set; }

    public Employee? Manager { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public string FullName => $"{FirstName} {LastName}";

    /// <summary>True until the last day of employment has passed (also for people hired in the future).</summary>
    public bool IsActiveOn(DateOnly date) => EmploymentEndDate is null || EmploymentEndDate >= date;

    [MemberNotNull(nameof(FirstName), nameof(LastName))]
    public void Rename(string firstName, string lastName)
    {
        FirstName = Guard.Required(firstName, nameof(firstName), NameMaxLength);
        LastName = Guard.Required(lastName, nameof(lastName), NameMaxLength);
    }

    public void SetEmploymentPeriod(DateOnly hireDate, DateOnly? endDate)
    {
        if (endDate < hireDate)
        {
            throw new DomainException("The employment end date cannot be earlier than the hire date.");
        }

        HireDate = hireDate;
        EmploymentEndDate = endDate;
    }

    /// <summary>Sets what the annual leave entitlement depends on besides the employment period.</summary>
    public void SetLeaveSeniority(int priorSeniorityMonths, bool isFirstJob)
    {
        if (priorSeniorityMonths is < 0 or > MaxPriorSeniorityMonths)
        {
            throw new DomainException($"Prior seniority is from 0 to {MaxPriorSeniorityMonths} months.");
        }

        PriorSeniorityMonths = priorSeniorityMonths;
        IsFirstJob = isFirstJob;
    }

    public void AssignTo(Guid? teamId, Guid? positionId)
    {
        TeamId = teamId;
        PositionId = positionId;
    }

    /// <summary>
    /// Sets the direct manager. Whether the manager exists and whether the change would create a
    /// cycle needs other employees' data, so the application service checks that.
    /// </summary>
    public void ReportTo(Guid? managerId)
    {
        if (managerId == Id)
        {
            throw new DomainException("An employee cannot be their own manager.");
        }

        ManagerId = managerId;
    }

    private static string NormalizeEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            throw new DomainException("A valid e-mail address is required.");
        }

        var normalized = email.Trim().ToLowerInvariant();
        if (normalized.Length > EmailMaxLength)
        {
            throw new DomainException($"E-mail cannot exceed {EmailMaxLength} characters.");
        }

        return normalized;
    }
}
