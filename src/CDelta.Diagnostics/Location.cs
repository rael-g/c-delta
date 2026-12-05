namespace CDelta.Diagnostics;

public readonly struct Location(string path, int line, int column)
{
    /// <summary>The path of a diagnostic with no location in a source.</summary>
    public const string Tool = "cdc";

    public string Path { get; } = path;

    public int Line { get; } = line;

    public int Column { get; } = column;
}
