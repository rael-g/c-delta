namespace CDelta.Core.Hooks;

internal sealed class HookOutput
{
    public List<HookSource> Sources { get; } = [];

    public List<HookDiagnostic> Diagnostics { get; } = [];

    public bool AskedForReferences { get; set; }
}
