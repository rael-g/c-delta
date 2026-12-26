using System.ComponentModel;
using System.Text.Json.Nodes;

namespace CDelta.Cli;

/// <summary>
/// The Debug Adapter Protocol server of <c>cdc dap</c>: it builds on <c>launch</c>, starts the native adapter and relays the
/// session, numbering the messages of each side as its own so those it adds fit in.
/// </summary>
internal sealed class DebugAdapterServer(Stream input, Stream output, IDebugBuilder builder, DebugAdapters adapters, StartAdapter start)
{
    private const int DisconnectWait = 10000;
    private const string DefaultAdapterId = "cdelta";
    private const string LaunchCommand = "launch";
    private const string InitializeCommand = "initialize";
    private const string ConfigurationDoneCommand = "configurationDone";
    private const string DisconnectCommand = "disconnect";
    private const string TerminateCommand = "terminate";
    private const string NotStoppedMessage = "notStopped";

    private readonly DapChannel _client = new(input, output);
    private readonly object _gate = new();
    private readonly Dictionary<int, int> _pending = [];
    private readonly Dictionary<int, int> _reverse = [];
    private readonly HashSet<int> _internal = [];
    private readonly ManualResetEventSlim _disconnected = new();
    private JsonNode? _initializeArguments;
    private IAdapterProcess? _adapter;
    private DapChannel? _native;
    private Thread? _reader;
    private JsonObject? _held;
    private int _heldClientSequence;
    private string? _directory;
    private int _clientSequence;
    private int _nativeSequence;
    private int? _configurationAfterLaunch;
    private bool _stopped;
    private bool _ending;
    private bool _terminatedSent;

    public int Run()
    {
        try
        {
            while (_client.Read() is { } message && Handle(message))
            {
            }
        }
        finally
        {
            Shutdown();
        }

        return 0;
    }

    private bool Handle(JsonObject message)
    {
        switch (message["type"]?.GetValue<string>())
        {
            case "request":
                return HandleRequest(message);
            case "response":
                ToNative(message);
                return true;
            default:
                return true;
        }
    }

    private bool HandleRequest(JsonObject message)
    {
        string command = message["command"]?.GetValue<string>() ?? string.Empty;
        int sequence = message["seq"]?.GetValue<int>() ?? 0;
        switch (command)
        {
            case InitializeCommand:
                _initializeArguments = message["arguments"]?.DeepClone();
                Reply(sequence, command, new JsonObject
                {
                    ["supportsConfigurationDoneRequest"] = true,
                    ["supportsTerminateRequest"] = true,
                });
                return true;
            case LaunchCommand:
                Launch(message, sequence);
                return true;
            case DisconnectCommand:
                return Disconnect(message, sequence);
        }

        if (_native is null || _stopped)
        {
            Fail(sequence, command, _stopped ? "the debug session has ended" : "nothing is being debugged: send launch first");
            return true;
        }

        ToNative(message, command == ConfigurationDoneCommand && ReleaseHeldLaunch());
        return true;
    }

    private void Launch(JsonObject message, int sequence)
    {
        JsonObject arguments = message["arguments"] as JsonObject ?? [];
        if (_native is not null || _held is not null)
        {
            Fail(sequence, LaunchCommand, "a program is already being debugged");
            return;
        }

        if (arguments["program"]?.GetValue<string>() is not { Length: > 0 } program)
        {
            Fail(sequence, LaunchCommand, "launch needs `program`: a project or a .csz file");
            return;
        }

        string? test = arguments["test"]?.GetValue<string>();
        (NativeAdapter? adapter, string? chosenError) = adapters.Choose(arguments["debugger"]?.GetValue<string>());
        if (adapter is null)
        {
            Fail(sequence, LaunchCommand, chosenError!);
            return;
        }

        _directory = Directory.CreateTempSubdirectory("cdelta-dap").FullName;
        Output("console", "building " + program + (test is null ? string.Empty : " for the test " + test));
        DebugBuild build = builder.Build(program, test, _directory);
        foreach (string line in build.Messages)
        {
            Output("stderr", line);
        }

        if (!build.Succeeded)
        {
            Fail(sequence, LaunchCommand, "the build failed", string.Join('\n', build.Messages));
            return;
        }

        string? formatter = adapter.Kind == NativeDebugger.Lldb ? build.LldbFormatter : build.GdbFormatter;
        JsonObject translated = LaunchTranslation.Translate(adapter.Kind, arguments, build.Executable, LaunchTranslation.ProgramArguments(arguments, test), build.Directory, formatter);
        IReadOnlyList<string> commandLine = adapter.Kind == NativeDebugger.Gdb ? LaunchTranslation.GdbArguments(build.Executable, build.Directory, formatter) : [];
        try
        {
            _adapter = start(adapter, commandLine, build.Directory);
        }
        catch (Exception error) when (error is Win32Exception or IOException or InvalidOperationException)
        {
            Fail(sequence, LaunchCommand, $"{adapter.Executable} could not be started: {error.Message}");
            return;
        }

        _native = new DapChannel(_adapter.Output, _adapter.Input);
        _reader = new Thread(ReadNative) { IsBackground = true, Name = "cdc dap native reader" };
        _reader.Start();
        SendInternal(InitializeCommand, _initializeArguments as JsonObject ?? new JsonObject { ["adapterID"] = DefaultAdapterId, ["linesStartAt1"] = true, ["columnsStartAt1"] = true, ["pathFormat"] = "path" });
        var launch = new JsonObject { ["type"] = "request", ["command"] = LaunchCommand, ["arguments"] = translated };
        if (adapter.Kind == NativeDebugger.Gdb)
        {
            _held = launch;
            _heldClientSequence = sequence;
            return;
        }

        launch["seq"] = sequence;
        ToNative(launch);
    }

    private bool ReleaseHeldLaunch()
    {
        if (_held is not { } launch)
        {
            return false;
        }

        _held = null;
        launch["seq"] = _heldClientSequence;
        ToNative(launch);
        return true;
    }

    private bool Disconnect(JsonObject message, int sequence)
    {
        if (_native is null || _stopped)
        {
            Reply(sequence, DisconnectCommand, null);
            return false;
        }

        _ending = true;
        ToNative(message);
        _disconnected.Wait(DisconnectWait);
        return false;
    }

    private void ToNative(JsonObject message, bool configurationAfterLaunch = false)
    {
        if (_native is null)
        {
            return;
        }

        lock (_gate)
        {
            int sequence = ++_nativeSequence;
            switch (message["type"]?.GetValue<string>())
            {
                case "request":
                    _pending[sequence] = message["seq"]?.GetValue<int>() ?? 0;
                    break;
                case "response" when message["request_seq"]?.GetValue<int>() is { } answered && _reverse.Remove(answered, out int original):
                    message["request_seq"] = original;
                    break;
            }

            if (configurationAfterLaunch)
            {
                _configurationAfterLaunch = sequence;
            }

            message["seq"] = sequence;
            _native.Write(message);
        }
    }

    private void SendInternal(string command, JsonObject arguments)
    {
        lock (_gate)
        {
            int sequence = ++_nativeSequence;
            _internal.Add(sequence);
            _native!.Write(new JsonObject { ["seq"] = sequence, ["type"] = "request", ["command"] = command, ["arguments"] = arguments });
        }
    }

    private void ReadNative()
    {
        while (_native!.Read() is { } message)
        {
            FromNative(message);
        }

        if (!_ending)
        {
            _stopped = true;
            SendTerminated();
        }
    }

    private void FromNative(JsonObject message)
    {
        string? type = message["type"]?.GetValue<string>();
        string? command = message["command"]?.GetValue<string>();
        lock (_gate)
        {
            if (type == "response" && message["request_seq"]?.GetValue<int>() is { } answered)
            {
                if (_internal.Remove(answered))
                {
                    if (command == InitializeCommand && message["success"]?.GetValue<bool>() == true && message["body"] is JsonObject capabilities)
                    {
                        SendClient(new JsonObject { ["type"] = "event", ["event"] = "capabilities", ["body"] = new JsonObject { ["capabilities"] = capabilities.DeepClone() } });
                    }

                    return;
                }

                if (_pending.Remove(answered, out int original))
                {
                    message["request_seq"] = original;
                }

                if (answered == _configurationAfterLaunch && message["success"]?.GetValue<bool>() == false && message["message"]?.GetValue<string>() == NotStoppedMessage)
                {
                    message["success"] = true;
                    message.Remove("message");
                }
            }
            else if (type == "request")
            {
                _reverse[_clientSequence + 1] = message["seq"]?.GetValue<int>() ?? 0;
            }
            else if (type == "event" && message["event"]?.GetValue<string>() == "terminated")
            {
                _terminatedSent = true;
            }

            SendClient(message);
        }

        if (type == "response" && command == DisconnectCommand)
        {
            _disconnected.Set();
        }
        else if (type == "response" && command == TerminateCommand)
        {
            _stopped = true;
            _adapter!.Stop(false);
            SendTerminated();
        }
    }

    private void SendTerminated()
    {
        lock (_gate)
        {
            if (!_terminatedSent)
            {
                _terminatedSent = true;
                SendClient(new JsonObject { ["type"] = "event", ["event"] = "terminated" });
            }
        }
    }

    private void SendClient(JsonObject message)
    {
        lock (_gate)
        {
            message["seq"] = ++_clientSequence;
            _client.Write(message);
        }
    }

    private void Reply(int requestSequence, string command, JsonObject? body)
    {
        var response = new JsonObject { ["type"] = "response", ["request_seq"] = requestSequence, ["success"] = true, ["command"] = command };
        if (body is not null)
        {
            response["body"] = body;
        }

        SendClient(response);
    }

    private void Fail(int requestSequence, string command, string message, string? details = null)
    {
        SendClient(new JsonObject
        {
            ["type"] = "response",
            ["request_seq"] = requestSequence,
            ["success"] = false,
            ["command"] = command,
            ["message"] = message,
            ["body"] = new JsonObject { ["error"] = new JsonObject { ["id"] = 1, ["format"] = details ?? message, ["showUser"] = true } },
        });
    }

    private void Output(string category, string text) =>
        SendClient(new JsonObject { ["type"] = "event", ["event"] = "output", ["body"] = new JsonObject { ["category"] = category, ["output"] = text + "\n" } });

    private void Shutdown()
    {
        _ending = true;
        _stopped = true;
        _adapter?.Stop(_disconnected.IsSet);
        _reader?.Join(DisconnectWait);
        if (_directory is not null)
        {
            try
            {
                Directory.Delete(_directory, true);
            }
            catch (IOException)
            {
            }
        }
    }
}
