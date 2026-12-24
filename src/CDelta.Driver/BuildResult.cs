namespace CDelta.Driver;

public sealed record BuildResult(int ExitCode, string? OutputPath, IReadOnlyList<string> Messages)
{
    public IReadOnlyList<string> GeneratedC { get; init; } = [];

    public string? Symbols { get; init; }

    public bool CarriesStdC { get; init; }

    public IReadOnlyList<string> Tests { get; init; } = [];

    public IReadOnlyDictionary<string, TestLocation> TestLocations { get; init; } = new Dictionary<string, TestLocation>();

    public IReadOnlyDictionary<string, string> TestPanics { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> ProjectionFiles { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> Surfaces { get; init; } = new Dictionary<string, string>();
}

public readonly record struct TestLocation(string File, int Line);
