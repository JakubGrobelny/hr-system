namespace HrSystem.Domain.Common;

/// <summary>Validation helpers shared by entities. Violations are reported as <see cref="DomainException"/>.</summary>
internal static class Guard
{
    /// <summary>Trims <paramref name="value"/> and checks that it is not empty and not longer than <paramref name="maxLength"/>.</summary>
    public static string Required(string? value, string field, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException($"Field '{field}' is required.");
        }

        return MaxLength(value.Trim(), field, maxLength);
    }

    /// <summary>Like <see cref="Required"/>, but turns an empty value into null.</summary>
    public static string? Optional(string? value, string field, int maxLength) =>
        string.IsNullOrWhiteSpace(value) ? null : MaxLength(value.Trim(), field, maxLength);

    private static string MaxLength(string value, string field, int maxLength) =>
        value.Length <= maxLength
            ? value
            : throw new DomainException($"Field '{field}' cannot exceed {maxLength} characters.");
}
