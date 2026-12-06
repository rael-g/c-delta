namespace Std;

/// <summary>How to start a child process.</summary>
public struct ProcessStartInfo
{
    /// <summary>The program to run.</summary>
    public string FileName;
    /// <summary>The directory the child starts in, or null for the current one.</summary>
    public string? WorkingDirectory;
    /// <summary>Whether the child's standard input is a pipe.</summary>
    public bool RedirectStandardInput;
    /// <summary>Whether the child's standard output is a pipe.</summary>
    public bool RedirectStandardOutput;
    /// <summary>Whether the child's standard error is a pipe.</summary>
    public bool RedirectStandardError;
}
