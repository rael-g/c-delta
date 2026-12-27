namespace CDelta.Core.Hooks;

public sealed record HookInput(string Path, string FullPath, byte[] Contents);
