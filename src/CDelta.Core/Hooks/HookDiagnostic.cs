namespace CDelta.Core.Hooks;

public sealed record HookDiagnostic(string Id, bool IsError, string Path, int Line, int Column, string Message);
