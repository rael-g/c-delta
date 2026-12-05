namespace CDelta.Core.Hooks;

public sealed record HookResult(string Key, string Method, IReadOnlyList<HookSource> Sources, IReadOnlyList<HookDiagnostic> Diagnostics);
