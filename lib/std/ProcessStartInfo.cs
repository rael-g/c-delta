namespace Std;

public struct ProcessStartInfo
{
    public string FileName;
    public string? WorkingDirectory;
    public bool RedirectStandardInput;
    public bool RedirectStandardOutput;
    public bool RedirectStandardError;
}
