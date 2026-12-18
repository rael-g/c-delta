using System.Diagnostics;

namespace CDelta.Cli;

internal interface IDotnetHost
{
    int Run(IReadOnlyList<string> arguments);
}

internal sealed class DotnetHost : IDotnetHost
{
    private const string Executable = "dotnet";

    public int Run(IReadOnlyList<string> arguments)
    {
        var start = new ProcessStartInfo(Executable) { UseShellExecute = false };
        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(start)!;
        process.WaitForExit();
        return process.ExitCode;
    }
}
