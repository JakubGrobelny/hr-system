using System.Net.Http.Json;

namespace HrSystem.Api.Tests.Infrastructure;

internal static class HttpClientExtensions
{
    public static async Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password = HrSystemApiFactory.Password)
    {
        return await client.PostAsJsonAsync("/api/auth/login", new { email, password });
    }

    public static async Task LoginAsAsync(this HttpClient client, string email)
    {
        var response = await client.LoginAsync(email);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Reads a successful JSON response; fails with the response body otherwise.</summary>
    public static async Task<T> ReadAsAsync<T>(this HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            Assert.Fail($"{(int)response.StatusCode} {response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }

        return (await response.Content.ReadFromJsonAsync<T>())!;
    }

    /// <summary>Creates a team through the HR API; the client must be signed in as HR.</summary>
    public static async Task<Team> CreateTeamAsync(this HttpClient client, string? name = null)
    {
        var response = await client.PostAsJsonAsync("/api/teams", new { name = name ?? $"Zespół {Guid.NewGuid():N}" });
        return await response.ReadAsAsync<Team>();
    }

    /// <summary>Creates a position through the HR API; the client must be signed in as HR.</summary>
    public static async Task<Position> CreatePositionAsync(this HttpClient client, string? name = null)
    {
        var response = await client.PostAsJsonAsync("/api/positions", new { name = name ?? $"Stanowisko {Guid.NewGuid():N}" });
        return await response.ReadAsAsync<Position>();
    }

    public static async Task<CurrentUser> GetCurrentUserAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<CurrentUser>("/api/auth/me"))!;

    /// <summary>Creates a client (customer); the HTTP client must be signed in as a manager.</summary>
    public static async Task<Client> CreateCustomerAsync(this HttpClient client, string? name = null)
    {
        var response = await client.PostAsJsonAsync("/api/clients", new { name = name ?? $"Klient {Guid.NewGuid():N}" });
        return await response.ReadAsAsync<Client>();
    }

    /// <summary>
    /// Creates a project, for a new client unless <paramref name="clientId"/> is given. The HTTP
    /// client must be signed in as a manager, who becomes the owner.
    /// </summary>
    public static async Task<Project> CreateProjectAsync(this HttpClient client, Guid? clientId = null, string? name = null)
    {
        clientId ??= (await client.CreateCustomerAsync()).Id;
        var response = await client.PostAsJsonAsync("/api/projects", new
        {
            name = name ?? $"Projekt {Guid.NewGuid():N}",
            description = "Opis projektu",
            clientId,
        });
        return await response.ReadAsAsync<Project>();
    }

    public static Task<HttpResponseMessage> ChangeProjectStatusAsync(this HttpClient client, Guid projectId, string status) =>
        client.PutAsJsonAsync($"/api/projects/{projectId}/status", new { status });

    public static Task<HttpResponseMessage> AddProjectMembersAsync(this HttpClient client, Guid projectId, params Guid[] employeeIds) =>
        client.PostAsJsonAsync($"/api/projects/{projectId}/members", new { employeeIds });

    public static Task<HttpResponseMessage> PostTimeEntryAsync(
        this HttpClient client, Guid projectId, DateOnly date, TimeOnly start, TimeOnly end, string description = "Implementacja") =>
        client.PostAsJsonAsync("/api/time-tracking/entries", new
        {
            projectId,
            description,
            date,
            startTime = start,
            endTime = end,
        });

    public static async Task<TimeEntry> CreateTimeEntryAsync(
        this HttpClient client, Guid projectId, DateOnly date, TimeOnly start, TimeOnly end, string description = "Implementacja") =>
        await (await client.PostTimeEntryAsync(projectId, date, start, end, description)).ReadAsAsync<TimeEntry>();

    public static Task<HttpResponseMessage> StartTimerAsync(this HttpClient client, Guid projectId, string description = "Spotkanie") =>
        client.PostAsJsonAsync("/api/time-tracking/timer/start", new { projectId, description });

    public static Task<HttpResponseMessage> SubmitTimesheetAsync(this HttpClient client, DateOnly weekStart) =>
        client.PostAsync($"/api/timesheets/week/{weekStart:yyyy-MM-dd}/submit", content: null);

    public static async Task<Timesheet> GetTimesheetWeekAsync(this HttpClient client, DateOnly weekStart) =>
        (await client.GetFromJsonAsync<Timesheet>($"/api/timesheets/week/{weekStart:yyyy-MM-dd}"))!;

    public static async Task<TimesheetSummary[]> GetPendingTimesheetsAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<TimesheetSummary[]>("/api/timesheets/pending"))!;

    public static Task<HttpResponseMessage> ApproveTimesheetAsync(this HttpClient client, Guid id) =>
        client.PostAsync($"/api/timesheets/{id}/approve", content: null);

    public static Task<HttpResponseMessage> RejectTimesheetAsync(this HttpClient client, Guid id, string? comment) =>
        client.PostAsJsonAsync($"/api/timesheets/{id}/reject", new { comment });

    public static async Task<NotificationList> GetNotificationsAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<NotificationList>("/api/notifications"))!;

    public static Task<HttpResponseMessage> PutTimeEntryAsync(
        this HttpClient client, Guid id, Guid projectId, DateOnly date, TimeOnly start, TimeOnly end, string description = "Implementacja") =>
        client.PutAsJsonAsync($"/api/time-tracking/entries/{id}", new
        {
            projectId,
            description,
            date,
            startTime = start,
            endTime = end,
        });

    /// <summary>The client must be signed in as an administrator.</summary>
    public static Task<HttpResponseMessage> CloseSettlementPeriodAsync(this HttpClient client, int year, int month) =>
        client.PostAsync($"/api/admin/settlement-periods/{year}/{month}/close", content: null);

    /// <summary>The client must be signed in as an administrator.</summary>
    public static async Task<SettlementPeriod[]> GetSettlementPeriodsAsync(this HttpClient client, int year) =>
        (await client.GetFromJsonAsync<SettlementPeriod[]>($"/api/admin/settlement-periods/{year}"))!;

    public static async Task<CalendarDay[]> GetCalendarDaysAsync(this HttpClient client, DateOnly from, DateOnly to) =>
        (await client.GetFromJsonAsync<CalendarDay[]>($"/api/calendar/days?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}"))!;

    /// <summary>Creates an employee through the HR API; the client must be signed in as HR.</summary>
    public static async Task<EmployeeRecord> CreateEmployeeAsync(
        this HttpClient client,
        Guid? managerId = null,
        Guid? teamId = null,
        Guid? positionId = null,
        string lastName = "Testowy",
        DateOnly? hireDate = null,
        int priorSeniorityMonths = 0,
        bool isFirstJob = false,
        int workingTimeNumerator = 1,
        int workingTimeDenominator = 1)
    {
        var response = await client.PostAsJsonAsync("/api/hr/employees", new
        {
            firstName = "Tomasz",
            lastName,
            email = $"{Guid.NewGuid():N}@hr.local",
            hireDate = hireDate ?? new DateOnly(2024, 4, 1),
            teamId,
            positionId,
            managerId,
            priorSeniorityMonths,
            isFirstJob,
            workingTimeNumerator,
            workingTimeDenominator,
        });
        return await response.ReadAsAsync<EmployeeRecord>();
    }

    /// <summary>Changes only the employee's working time, through the HR API; the client must be signed in as HR.</summary>
    public static async Task<HttpResponseMessage> SetWorkingTimeAsync(this HttpClient client, Guid employeeId, int numerator, int denominator)
    {
        var employee = (await client.GetFromJsonAsync<EmployeeRecord>($"/api/hr/employees/{employeeId}"))!;
        return await client.PutAsJsonAsync($"/api/hr/employees/{employeeId}", new
        {
            employee.FirstName,
            employee.LastName,
            employee.HireDate,
            employee.EmploymentEndDate,
            TeamId = employee.Team?.Id,
            PositionId = employee.Position?.Id,
            ManagerId = employee.Manager?.Id,
            employee.PriorSeniorityMonths,
            employee.IsFirstJob,
            WorkingTimeNumerator = numerator,
            WorkingTimeDenominator = denominator,
        });
    }

    public static async Task<MonthlyWorkTime> GetMonthlyWorkTimeAsync(this HttpClient client, int year, int month) =>
        (await client.GetFromJsonAsync<MonthlyWorkTime>($"/api/time-tracking/months/{year}/{month}"))!;

    public static Task<HttpResponseMessage> RequestAbsenceAsync(
        this HttpClient client, string type, DateOnly startDate, DateOnly endDate, string? comment = null) =>
        client.PostAsJsonAsync("/api/absences", new { type, startDate, endDate, comment });

    public static async Task<AbsenceRequest> CreateAbsenceAsync(
        this HttpClient client, string type, DateOnly startDate, DateOnly endDate, string? comment = null) =>
        await (await client.RequestAbsenceAsync(type, startDate, endDate, comment)).ReadAsAsync<AbsenceRequest>();

    public static Task<HttpResponseMessage> GetAbsenceCalendarResponseAsync(this HttpClient client, DateOnly from, DateOnly to, Guid? teamId = null) =>
        client.GetAsync($"/api/absences/calendar?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}{(teamId is { } id ? $"&teamId={id}" : "")}");

    public static async Task<AbsenceCalendar> GetAbsenceCalendarAsync(this HttpClient client, DateOnly from, DateOnly to, Guid? teamId = null) =>
        await (await client.GetAbsenceCalendarResponseAsync(from, to, teamId)).ReadAsAsync<AbsenceCalendar>();

    public static async Task<LeaveBalance> GetLeaveBalanceAsync(this HttpClient client, int year) =>
        (await client.GetFromJsonAsync<LeaveBalance>($"/api/absences/balance?year={year}"))!;

    public static async Task<PendingAbsenceRequest[]> GetPendingAbsencesAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<PendingAbsenceRequest[]>("/api/absences/pending"))!;

    public static Task<HttpResponseMessage> ApproveAbsenceAsync(this HttpClient client, Guid id) =>
        client.PostAsync($"/api/absences/{id}/approve", content: null);

    public static Task<HttpResponseMessage> RejectAbsenceAsync(this HttpClient client, Guid id, string? comment) =>
        client.PostAsJsonAsync($"/api/absences/{id}/reject", new { comment });

    public static Task<HttpResponseMessage> CancelAbsenceAsync(this HttpClient client, Guid id) =>
        client.PostAsync($"/api/absences/{id}/cancel", content: null);

    /// <summary>Assigns a deputy to the signed-in user, or (for HR) to <paramref name="principalId"/>.</summary>
    public static Task<HttpResponseMessage> AssignDeputyAsync(
        this HttpClient client, Guid deputyId, DateOnly startDate, DateOnly endDate, Guid? principalId = null) =>
        client.PostAsJsonAsync("/api/deputies", new { principalId, deputyId, startDate, endDate });

    public static Task<HttpResponseMessage> RevokeDeputyAsync(this HttpClient client, Guid id) =>
        client.PostAsync($"/api/deputies/{id}/revoke", content: null);

    public static async Task<MyDeputies> GetMyDeputiesAsync(this HttpClient client) =>
        (await client.GetFromJsonAsync<MyDeputies>("/api/deputies"))!;

    /// <summary>The client must be signed in as HR.</summary>
    public static async Task<EmployeeLeave> GetEmployeeLeaveAsync(this HttpClient client, Guid employeeId, int year) =>
        (await client.GetFromJsonAsync<EmployeeLeave>($"/api/hr/employees/{employeeId}/leave/{year}"))!;

    /// <summary>The client must be signed in as HR.</summary>
    public static Task<HttpResponseMessage> AddLeaveAdjustmentAsync(this HttpClient client, Guid employeeId, int year, int minutes, string? reason) =>
        client.PostAsJsonAsync($"/api/hr/employees/{employeeId}/leave/{year}/adjustments", new { minutes, reason });
}
