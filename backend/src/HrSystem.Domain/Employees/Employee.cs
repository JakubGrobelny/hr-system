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

    /// <summary>
    /// The minutes of a full-time working day (art. 129 §1 of the Labour Code: 8 hours), which are
    /// also the minutes of a day of leave (art. 154² §2).
    /// </summary>
    public const int MinutesPerFullDay = 480;

    /// <summary>The largest denominator of the working time fraction, e.g. 15/16.</summary>
    public const int MaxWorkingTimeDenominator = 16;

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

    /// <summary>
    /// The numerator of the part of full time the employee works (wymiar etatu), e.g. 3 of 3/4. The
    /// employee's working time norms and annual leave are proportional to it.
    /// </summary>
    public int WorkingTimeNumerator { get; private set; } = 1;

    /// <summary>The denominator of the working time fraction, e.g. 4 of 3/4.</summary>
    public int WorkingTimeDenominator { get; private set; } = 1;

    /// <summary>The employee's working day in minutes: 8 hours times the working time fraction.</summary>
    public int DailyMinutes => MinutesPerFullDay * WorkingTimeNumerator / WorkingTimeDenominator;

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

    /// <summary>
    /// Sets the part of full time the employee works, stored in lowest terms. A working day has to be
    /// a whole number of minutes, so that every norm and day of leave computed from it is one too.
    /// A change applies to the leave of the whole year it is made in; HR corrects it if needed.
    /// </summary>
    public void SetWorkingTime(int numerator, int denominator)
    {
        if (denominator is < 1 or > MaxWorkingTimeDenominator || numerator < 1 || numerator > denominator)
        {
            throw new DomainException($"The working time is a fraction from 1/{MaxWorkingTimeDenominator} to 1/1 of full time.");
        }

        if (MinutesPerFullDay * numerator % denominator != 0)
        {
            throw new DomainException(
                $"A working time of {numerator}/{denominator} gives a working day that is not a whole number of minutes.");
        }

        var divisor = GreatestCommonDivisor(numerator, denominator);
        WorkingTimeNumerator = numerator / divisor;
        WorkingTimeDenominator = denominator / divisor;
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

    private static int GreatestCommonDivisor(int a, int b) => b == 0 ? a : GreatestCommonDivisor(b, a % b);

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
