namespace CDelta.Driver;

public sealed record CompilerOptions(
    IReadOnlyList<string> Files,
    string Target,
    string Mode,
    string? OutputPath,
    string Toolchain,
    bool EmitC,
    string? DumpIrStage,
    bool Verbose,
    bool Time,
    ProjectPlan? Plan = null,
    bool ImportsOnly = false,
    IReadOnlyDictionary<string, string>? BuildOptions = null,
    bool IsTest = false,
    bool ReferenceOnly = false,
    bool Stripped = false,
    bool CheckOnly = false,
    IReadOnlyDictionary<string, string>? Overlays = null,
    bool GenerateOnly = false,
    BindingSession? Session = null,
    TimeSpan LoadTime = default,
    bool EmulatedInt128 = false);
