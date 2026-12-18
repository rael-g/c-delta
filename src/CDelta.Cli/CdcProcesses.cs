using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;

namespace CDelta.Cli;

/// <summary>The <c>cdc</c> processes the server starts for the commands of the lenses.</summary>
internal sealed class CdcProcesses
{
    private const string HostName = "dotnet";

    private readonly ConcurrentDictionary<Process, bool> _running = new();

    /// <summary>Runs <c>cdc</c> in the directory, hands each line it writes, standard error included, to the callback and returns its exit code.</summary>
    public int Start(IReadOnlyList<string> arguments, string directory, Action<string> output)
    {
        string file = Environment.ProcessPath!;
        var info = new ProcessStartInfo(file)
        {
            WorkingDirectory = directory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
        };
        if (Path.GetFileNameWithoutExtension(file) == HostName)
        {
            info.ArgumentList.Add(Assembly.GetEntryAssembly()!.Location);
        }

        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using Process process = Process.Start(info)!;
        _running[process] = true;
        process.StandardInput.Close();
        object gate = new();
        void Forward(string? line)
        {
            if (line is not null)
            {
                lock (gate)
                {
                    output(line);
                }
            }
        }

        process.OutputDataReceived += (_, received) => Forward(received.Data);
        process.ErrorDataReceived += (_, received) => Forward(received.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.WaitForExit();
        _running.TryRemove(process, out _);
        return process.ExitCode;
    }

    public void StopAll()
    {
        foreach (Process process in _running.Keys)
        {
            try
            {
                process.Kill(true);
            }
            catch (InvalidOperationException)
            {
            }
        }
    }
}
