namespace CDelta.Diagnostics;

public readonly struct Diagnostic(DiagnosticCode code, Location location, IReadOnlyList<Note> notes, string construct = "")
{
    public DiagnosticCode Code { get; } = code;

    public Location Location { get; } = location;

    public IReadOnlyList<Note> Notes { get; } = notes;

    /// <summary>What replaces <c>&lt;construct&gt;</c> in the message, or empty.</summary>
    public string Construct { get; } = construct;
}
