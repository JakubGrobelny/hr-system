namespace HrSystem.Application.Common;

/// <summary>A reference to another entity in a response: its id and display name.</summary>
public sealed record EntityRef(Guid Id, string Name);
