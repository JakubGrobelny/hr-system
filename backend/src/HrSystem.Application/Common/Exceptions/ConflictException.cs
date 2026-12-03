namespace HrSystem.Application.Common.Exceptions;

/// <summary>
/// Thrown when an operation conflicts with the current state of the data,
/// e.g. a duplicate name or deleting a team that still has members.
/// </summary>
public sealed class ConflictException(string message) : Exception(message);
