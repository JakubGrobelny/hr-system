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

    /// <summary>Creates an employee through the HR API; the client must be signed in as HR.</summary>
    public static async Task<EmployeeRecord> CreateEmployeeAsync(
        this HttpClient client,
        Guid? managerId = null,
        Guid? teamId = null,
        Guid? positionId = null,
        string lastName = "Testowy")
    {
        var response = await client.PostAsJsonAsync("/api/hr/employees", new
        {
            firstName = "Tomasz",
            lastName,
            email = $"{Guid.NewGuid():N}@hr.local",
            hireDate = new DateOnly(2024, 4, 1),
            teamId,
            positionId,
            managerId,
        });
        return await response.ReadAsAsync<EmployeeRecord>();
    }
}
