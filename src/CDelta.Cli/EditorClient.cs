using System.Diagnostics;
using System.Text.Json.Nodes;
using CDelta.Editor.Protocol;

namespace CDelta.Cli;

/// <summary>The connection from <c>cdc lsp</c> to the <c>cdelta-editor</c> program it starts.</summary>
internal sealed class EditorClient : IDisposable
{
    internal const string ProgramName = "cdelta-editor";
    internal const string OverrideVariable = "CDELTA_EDITOR";
    private const int RefusedCode = CDelta.Editor.Protocol.RefusalCode.Refused;
    private const int MaxStarts = 3;
    private const int ReplyTimeoutMilliseconds = 30000;
    private const int ExitTimeoutMilliseconds = 3000;
    private const string PackagedDirectory = "editor";
    private const string DevelopmentProject = "CDelta.Editor";

    private readonly Func<string, string?> _environment;
    private readonly string _baseDirectory;
    private readonly Action<string> _log;
    private readonly Dictionary<string, string> _sent = new(StringComparer.Ordinal);
    private Process? _process;
    private LanguageChannel? _channel;
    private int _starts;
    private int _next;

    public EditorClient(Func<string, string?> environment, string baseDirectory, Action<string> log)
    {
        _environment = environment;
        _baseDirectory = baseDirectory;
        _log = log;
    }

    /// <summary>Where the program is: in the <c>editor</c> directory of the package, next to <c>cdc</c>, or in the build output of a development tree.</summary>
    public static (string File, string? Host)? Locate(Func<string, string?> environment, string baseDirectory)
    {
        if (environment(OverrideVariable) is { Length: > 0 } chosen)
        {
            return File.Exists(chosen) ? Launch(chosen, environment) : null;
        }

        string configuration = Path.GetFileName(baseDirectory.TrimEnd(Path.DirectorySeparatorChar));
        string development = Path.GetFullPath(Path.Combine(baseDirectory, "..", "..", DevelopmentProject, configuration, ProgramName + ".dll"));
        if (File.Exists(development))
        {
            return Launch(development, environment);
        }

        string executable = OperatingSystem.IsWindows() ? ProgramName + ".exe" : ProgramName;
        foreach (string directory in new[] { Path.Combine(baseDirectory, PackagedDirectory), baseDirectory })
        {
            string beside = Path.Combine(directory, executable);
            if (File.Exists(beside))
            {
                return (beside, null);
            }
        }

        return null;
    }

    public JsonNode? Request(string method, JsonNode? parameters) => Request(method, parameters, out _);

    /// <summary>Asks the program; a refusal it states on purpose comes back as its message.</summary>
    public JsonNode? Request(string method, JsonNode? parameters, out string? refusal)
    {
        refusal = null;
        if (!Ensure())
        {
            return null;
        }

        try
        {
            int id = ++_next;
            _channel!.Write(new JsonObject { ["id"] = id, ["method"] = method, ["params"] = parameters?.DeepClone() });
            while (true)
            {
                JsonObject? message = Read();
                if (message is null)
                {
                    throw new IOException("the program closed its output");
                }

                if (message["id"]?.GetValue<int>() != id)
                {
                    continue;
                }

                if (message["error"] is { } error)
                {
                    if (error["code"]?.GetValue<int>() == RefusedCode)
                    {
                        refusal = error["message"]?.GetValue<string>();
                        return null;
                    }

                    _log($"{ProgramName} failed {method}: {error["message"]}");
                    return null;
                }

                return message["result"]?.DeepClone();
            }
        }
        catch (Exception exception) when (exception is IOException or TimeoutException or InvalidOperationException or ObjectDisposedException)
        {
            _log($"{ProgramName} stopped: {exception.Message}");
            Stop();
            return null;
        }
    }

    /// <summary>Tells the program what a workspace holds, unless it was told exactly that already.</summary>
    public void Synchronize(string workspace, JsonObject description)
    {
        if (!Ensure())
        {
            return;
        }

        string text = description.ToJsonString();
        if (_sent.TryGetValue(workspace, out string? known) && known == text)
        {
            return;
        }

        try
        {
            _channel!.Write(new JsonObject { ["method"] = WorkspaceMessage.Method, ["params"] = description.DeepClone() });
            _sent[workspace] = text;
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException or ObjectDisposedException)
        {
            _log($"{ProgramName} stopped: {exception.Message}");
            Stop();
        }
    }

    public void Dispose()
    {
        if (_process is { HasExited: false } process)
        {
            try
            {
                _channel!.Write(new JsonObject { ["id"] = ++_next, ["method"] = "shutdown" });
                _channel.Write(new JsonObject { ["method"] = "exit" });
                process.WaitForExit(ExitTimeoutMilliseconds);
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException)
            {
                _log($"{ProgramName} did not shut down: {exception.Message}");
            }
        }

        Stop();
    }

    private static (string File, string? Host)? Launch(string path, Func<string, string?> environment) =>
        path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) ? (path, environment("DOTNET_HOST_PATH") ?? "dotnet") : (path, null);

    private bool Ensure()
    {
        if (_process is { HasExited: false })
        {
            return true;
        }

        Stop();
        if (_starts >= MaxStarts)
        {
            return false;
        }

        _starts++;
        if (Locate(_environment, _baseDirectory) is not { } located)
        {
            _starts = MaxStarts;
            _log($"{ProgramName} was not found; the editor services are off");
            return false;
        }

        var info = new ProcessStartInfo(located.Host ?? located.File)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        if (located.Host is not null)
        {
            info.ArgumentList.Add(located.File);
        }

        try
        {
            if (located.Host is null && !OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(located.File, File.GetUnixFileMode(located.File) | UnixFileMode.UserExecute);
            }

            _process = Process.Start(info);
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException or UnauthorizedAccessException or IOException)
        {
            _log($"{ProgramName} did not start: {exception.Message}");
            return false;
        }

        _channel = new LanguageChannel(_process!.StandardOutput.BaseStream, _process.StandardInput.BaseStream);
        return true;
    }

    private JsonObject? Read()
    {
        Task<JsonObject?> pending = Task.Run(_channel!.Read);
        if (!pending.Wait(ReplyTimeoutMilliseconds))
        {
            throw new TimeoutException($"{ProgramName} did not answer in {ReplyTimeoutMilliseconds} ms");
        }

        return pending.Result;
    }

    private void Stop()
    {
        if (_process is { } process)
        {
            if (!process.HasExited)
            {
                process.Kill();
            }

            process.Dispose();
        }

        _process = null;
        _channel = null;
        _sent.Clear();
    }
}
