using CDelta.Diagnostics;

namespace CDelta.Ir;

public readonly record struct ProviderRequest(RequestKind Kind, int Declaration);

public sealed record ProviderDiagnostic(
    string Code,
    byte Severity,
    Location Location,
    string Construct,
    IReadOnlyList<Note> Notes,
    string Message)
{
    public const byte Error = 0;

    public const byte Warning = 1;
}

public sealed class ProviderResponse
{
    public required RequestKind Kind { get; init; }

    public required Module Additions { get; init; }

    public Body? Body { get; init; }

    public IReadOnlyList<int> Ids { get; init; } = [];

    public bool HasErrors { get; init; }

    public IReadOnlyList<Reference> References { get; init; } = [];

    public IReadOnlyList<ProviderDiagnostic> Diagnostics { get; init; } = [];
}

public readonly record struct RecordedOption(string Name, string Value, string? Type);

public readonly record struct RecordedRoot(string PackageName, string Directory);

public sealed record RecordedFacts(
    int Mode,
    Target Target,
    bool LinkLibC,
    bool IsTest,
    IReadOnlyList<RecordedOption> Options,
    string PackageRoot,
    IReadOnlyList<RecordedRoot>? DependencyRoots,
    RecordedHook? Hook = null);

public readonly record struct RecordedInput(string Path, string FullPath, byte[] Contents);

/// <summary>What a record of a run of the hooks of one kind holds besides the facts of the build.</summary>
public sealed record RecordedHook(int Kind, IReadOnlyList<RecordedInput> Inputs, string SourcesHash);

public readonly record struct ProviderExchange(ProviderRequest Request, ProviderResponse Response);

public sealed record ProviderRecord(RecordedFacts Facts, Module Module, IReadOnlyList<ProviderExchange> Exchanges);
