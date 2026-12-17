namespace CDelta.Core.Hooks;

public sealed record HookCaching(string Directory, string SourcesHash, Action<string>? Used = null);
