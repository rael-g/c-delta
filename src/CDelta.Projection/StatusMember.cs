namespace CDelta.Projection;

public readonly record struct StatusMember(string CName, string Name, Int128 Value, bool Success);
