namespace CDelta.Frontend.CSharp;

/// <summary>Remembers the errors a source package reports, by a key of its content.</summary>
public interface IVerdictStore
{
    /// <summary>The remembered error lines, or null when the key has no usable entry.</summary>
    IReadOnlyList<string>? TryRead(string key);

    void Write(string key, IReadOnlyList<string> errors);
}
