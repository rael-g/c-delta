using System.Diagnostics;

namespace CDelta.Cli;

/// <summary>The native debugger's adapter, started by <c>cdc dap</c>, with the debuggee below it.</summary>
internal interface IAdapterProcess
{
    Stream Input { get; }

    Stream Output { get; }

    /// <summary>Ends the adapter and the debuggee: waits for them when asked to, then kills what is left of the tree.</summary>
    void Stop(bool graceful);
}

internal delegate IAdapterProcess StartAdapter(NativeAdapter adapter, IReadOnlyList<string> arguments, string directory);

internal sealed class NativeAdapterProcess : IAdapterProcess
{
    private const int GracePeriod = 3000;
    private const int KillPeriod = 5000;

    private readonly Process _process;

    private NativeAdapterProcess(Process process) => _process = process;

    public Stream Input => _process.StandardInput.BaseStream;

    public Stream Output => _process.StandardOutput.BaseStream;

    public static IAdapterProcess Start(NativeAdapter adapter, IReadOnlyList<string> arguments, string directory)
    {
        var info = new ProcessStartInfo(adapter.Executable)
        {
            WorkingDirectory = directory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        return new NativeAdapterProcess(Process.Start(info)!);
    }

    public void Stop(bool graceful)
    {
        try
        {
            _process.StandardInput.Close();
        }
        catch (IOException)
        {
        }

        if (graceful && _process.WaitForExit(GracePeriod))
        {
            return;
        }

        try
        {
            _process.Kill(true);
        }
        catch (InvalidOperationException)
        {
        }

        _process.WaitForExit(KillPeriod);
    }
}
