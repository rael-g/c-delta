using System.IO.Pipes;
using System.Text.Json.Nodes;

namespace CDelta.Cli.Tests;

public sealed class DebugAdapterTests
{
    private const string Executable = "/work/debuggee";
    private const string Directory = "/work/app";
    private const string GdbFormatter = "/work/app/App.gdb.py";
    private const string LldbFormatter = "/work/app/App.lldb.py";
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(20);

    private sealed class Pipe
    {
        private readonly AnonymousPipeServerStream _write = new(PipeDirection.Out);

        public Pipe() => Read = new AnonymousPipeClientStream(PipeDirection.In, _write.ClientSafePipeHandle);

        public Stream Write => _write;

        public Stream Read { get; }
    }

    private sealed class ClosedAtFlushStream : MemoryStream
    {
        public override void Flush() => throw new ObjectDisposedException(nameof(ClosedAtFlushStream));
    }

    private sealed class FakeProcess : IAdapterProcess
    {
        private readonly Pipe _toAdapter = new();
        private readonly Pipe _fromAdapter = new();

        public FakeProcess() => Adapter = new DapChannel(_toAdapter.Read, _fromAdapter.Write);

        public DapChannel Adapter { get; }

        public Stream Input => _toAdapter.Write;

        public Stream Output => _fromAdapter.Read;

        public List<bool> Stops { get; } = [];

        public void Stop(bool graceful)
        {
            Stops.Add(graceful);
            _fromAdapter.Write.Dispose();
        }
    }

    private sealed class FakeBuilder(DebugBuild result) : IDebugBuilder
    {
        public List<(string Program, string? Test)> Calls { get; } = [];

        public DebugBuild Build(string program, string? test, string outputDirectory)
        {
            Calls.Add((program, test));
            return result;
        }
    }

    private sealed class Harness : IDisposable
    {
        private readonly Pipe _clientToServer = new();
        private readonly Pipe _serverToClient = new();
        private readonly Task<int> _server;

        public Harness(DebugBuild build, Func<string, string?> find, bool lldbOnly = false)
        {
            Builder = new FakeBuilder(build);
            Client = new DapChannel(_serverToClient.Read, _clientToServer.Write);
            Native = new FakeProcess();
            _server = OnOwnThread(() => new DebugAdapterServer(
                _clientToServer.Read,
                _serverToClient.Write,
                Builder,
                new DebugAdapters(find, lldbOnly),
                (adapter, arguments, directory) =>
                {
                    ServedOnThreadPool = Thread.CurrentThread.IsThreadPoolThread;
                    Started.Add((adapter, [.. arguments], directory));
                    return Native;
                }).Run());
        }

        public FakeBuilder Builder { get; }

        public DapChannel Client { get; }

        public FakeProcess Native { get; }

        public List<(NativeAdapter Adapter, string[] Arguments, string Directory)> Started { get; } = [];

        public bool? ServedOnThreadPool { get; private set; }

        public int Sequence { get; private set; }

        public JsonObject? Disconnected { get; private set; }

        public int Request(string command, JsonObject? arguments = null)
        {
            var message = new JsonObject { ["seq"] = ++Sequence, ["type"] = "request", ["command"] = command };
            if (arguments is not null)
            {
                message["arguments"] = arguments;
            }

            Client.Write(message);
            return Sequence;
        }

        public JsonObject FromServer() => Read(Client);

        public JsonObject FromNative() => Read(Native.Adapter);

        public JsonObject Refuse(JsonObject request, string refusal)
        {
            string command = request["command"]!.GetValue<string>();
            Native.Adapter.Write(new JsonObject { ["seq"] = 0, ["type"] = "response", ["request_seq"] = request["seq"]!.GetValue<int>(), ["success"] = false, ["command"] = command, ["message"] = refusal });
            JsonObject answer = FromServer();
            while (answer["command"]?.GetValue<string>() != command)
            {
                answer = FromServer();
            }

            return answer;
        }

        public int Finish()
        {
            Client.Write(new JsonObject { ["seq"] = ++Sequence, ["type"] = "request", ["command"] = "disconnect" });
            if (Started.Count > 0)
            {
                Disconnected = FromNative();
                Native.Adapter.Write(new JsonObject { ["seq"] = 0, ["type"] = "response", ["request_seq"] = Disconnected["seq"]!.GetValue<int>(), ["success"] = true, ["command"] = "disconnect" });
            }

            return _server.Wait(_patience) ? _server.Result : throw new TimeoutException("the server did not end");
        }

        public void Dispose()
        {
            _clientToServer.Write.Dispose();
            _server.Wait(_patience);
        }

        public static Task<T> OnOwnThread<T>(Func<T> blocking) =>
            Task.Factory.StartNew(blocking, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

        private static JsonObject Read(DapChannel channel)
        {
            Task<JsonObject?> next = OnOwnThread(channel.Read);
            Assert.True(next.Wait(_patience), "no message arrived");
            return next.Result ?? throw new InvalidOperationException("the stream ended");
        }
    }

    private static DebugBuild Built() => new(true, ["warning: unused"], Executable, Directory, GdbFormatter, LldbFormatter);

    private static Func<string, string?> OnPath(params string[] names) => name => names.Contains(name) ? "/usr/bin/" + name : null;

    private static JsonObject Launch(params (string Key, JsonNode? Value)[] arguments)
    {
        var launch = new JsonObject { ["program"] = "/work/app/app.csproj" };
        foreach ((string key, JsonNode? value) in arguments)
        {
            launch[key] = value;
        }

        return launch;
    }

    private static NativeAdapter Lldb => new(NativeDebugger.Lldb, "/usr/bin/lldb-dap");

    private static NativeAdapter Gdb => new(NativeDebugger.Gdb, "/usr/bin/gdb");

    [Fact]
    public void LldbIsLaunchedWithTheBuiltProgramAndTheFormatterScript()
    {
        var client = new JsonObject
        {
            ["program"] = "/work/app/app.csproj",
            ["args"] = new JsonArray("one", "two"),
            ["cwd"] = "/elsewhere",
            ["env"] = new JsonObject { ["A"] = "1", ["B"] = "2" },
            ["stopOnEntry"] = true,
            ["initCommands"] = new JsonArray("settings set target.x 1"),
            ["sourceMap"] = new JsonArray(),
        };

        JsonObject native = LaunchTranslation.Translate(NativeDebugger.Lldb, client, Executable, LaunchTranslation.ProgramArguments(client, null), Directory, LldbFormatter);

        Assert.Equal(Executable, native["program"]!.GetValue<string>());
        Assert.Equal(["one", "two"], native["args"]!.AsArray().Select(a => a!.GetValue<string>()));
        Assert.Equal("/elsewhere", native["cwd"]!.GetValue<string>());
        Assert.Equal(["A=1", "B=2"], native["env"]!.AsArray().Select(a => a!.GetValue<string>()));
        Assert.True(native["stopOnEntry"]!.GetValue<bool>());
        Assert.NotNull(native["sourceMap"]);
        string[] commands = [.. native["initCommands"]!.AsArray().Select(a => a!.GetValue<string>())];
        Assert.Equal(LaunchTranslation.LoadLldbFormatter(LldbFormatter), commands[0]);
        Assert.Contains(LldbFormatter, commands[0]);
        Assert.Equal("settings set target.x 1", commands[1]);
        Assert.Null(native["test"]);
        Assert.Null(native["debugger"]);
    }

    [Fact]
    public void GdbIsLaunchedWithTheBuiltProgramAndAnObjectEnvironment()
    {
        var client = new JsonObject { ["program"] = "/work/app/app.csproj", ["env"] = new JsonObject { ["A"] = "1" }, ["stopOnEntry"] = true };

        JsonObject native = LaunchTranslation.Translate(NativeDebugger.Gdb, client, Executable, [], Directory, GdbFormatter);

        Assert.Equal(Executable, native["program"]!.GetValue<string>());
        Assert.Equal(Directory, native["cwd"]!.GetValue<string>());
        Assert.Equal("1", native["env"]!["A"]!.GetValue<string>());
        Assert.True(native["stopAtBeginningOfMainSubprogram"]!.GetValue<bool>());
        Assert.Null(native["initCommands"]);
        Assert.Equal(["-i", "dap", "-cd", Directory, "-iex", "source " + GdbFormatter, Executable], LaunchTranslation.GdbArguments(Executable, Directory, GdbFormatter));
    }

    [Fact]
    public void ATestIsLaunchedThroughTheRunOptionOfTheTestProgram()
    {
        var client = new JsonObject { ["program"] = "/work/app/app.csproj", ["test"] = "Sample.Pair.Second", ["args"] = new JsonArray("ignored") };

        Assert.Equal(["--run", "Sample.Pair.Second"], LaunchTranslation.ProgramArguments(client, "Sample.Pair.Second"));
    }

    [Fact]
    public void WithoutAFormatterNothingIsLoaded()
    {
        JsonObject native = LaunchTranslation.Translate(NativeDebugger.Lldb, new JsonObject(), Executable, [], Directory, null);

        Assert.Empty(native["initCommands"]!.AsArray());
        Assert.Equal(["-i", "dap", "-cd", Directory, Executable], LaunchTranslation.GdbArguments(Executable, Directory, null));
    }

    [Fact]
    public void LldbIsChosenBeforeGdbOnLinux()
    {
        var adapters = new DebugAdapters(OnPath("gdb", "lldb-dap"), false);

        Assert.Equal(Lldb, adapters.Choose(null).Adapter);
    }

    [Fact]
    public void GdbIsChosenOnLinuxWhenNoLldbDapIsThere()
    {
        var adapters = new DebugAdapters(OnPath("gdb", "lldb"), false);

        Assert.Equal(Gdb, adapters.Choose(null).Adapter);
    }

    [Fact]
    public void AVersionedLldbDapIsFoundNewestFirst()
    {
        var adapters = new DebugAdapters(OnPath("gdb", "lldb-dap-18", "lldb-dap-19"), false);

        Assert.Equal(new NativeAdapter(NativeDebugger.Lldb, "/usr/bin/lldb-dap-19"), adapters.Choose(null).Adapter);
    }

    [Fact]
    public void TheRequestedDebuggerWinsOverTheOrder()
    {
        var adapters = new DebugAdapters(OnPath("gdb", "lldb-dap"), false);

        Assert.Equal(Gdb, adapters.Choose("gdb").Adapter);
        Assert.Equal(Lldb, adapters.Choose("lldb").Adapter);
    }

    [Fact]
    public void OnMacOsAndWindowsOnlyLldbDapIsUsed()
    {
        var adapters = new DebugAdapters(OnPath("gdb"), true);

        (NativeAdapter? adapter, string? error) = adapters.Choose(null);

        Assert.Null(adapter);
        Assert.Contains("lldb-dap", error);
    }

    [Fact]
    public void ARequestedDebuggerThatIsMissingNamesWhatToInstall()
    {
        var adapters = new DebugAdapters(OnPath("lldb-dap"), false);

        Assert.Contains("GDB 14", adapters.Choose("gdb").Error);
        Assert.Contains("unknown", adapters.Choose("windbg").Error);
        Assert.Contains("install", new DebugAdapters(OnPath(), false).Choose(null).Error);
    }

    [Fact]
    public void OnlyTheLaunchIsRewrittenAndTheOrderOfEveryMessageIsKept()
    {
        using var harness = new Harness(Built(), OnPath("lldb-dap", "gdb"));
        JsonObject breakpoints = new() { ["source"] = new JsonObject { ["path"] = "/work/app/Program.csz" }, ["breakpoints"] = new JsonArray(new JsonObject { ["line"] = 7 }) };

        int initialize = harness.Request("initialize", new JsonObject { ["adapterID"] = "cdelta" });
        JsonObject initialized = harness.FromServer();
        int launch = harness.Request("launch", Launch(("args", new JsonArray("x"))));
        JsonObject nativeInitialize = harness.FromNative();
        JsonObject nativeLaunch = harness.FromNative();
        harness.Native.Adapter.Write(new JsonObject { ["seq"] = 0, ["type"] = "response", ["request_seq"] = nativeInitialize["seq"]!.GetValue<int>(), ["success"] = true, ["command"] = "initialize", ["body"] = new JsonObject { ["supportsStepBack"] = false } });
        harness.Native.Adapter.Write(new JsonObject { ["seq"] = 0, ["type"] = "response", ["request_seq"] = nativeLaunch["seq"]!.GetValue<int>(), ["success"] = true, ["command"] = "launch" });
        harness.Native.Adapter.Write(new JsonObject { ["seq"] = 0, ["type"] = "event", ["event"] = "initialized" });
        int setBreakpoints = harness.Request("setBreakpoints", breakpoints);
        JsonObject nativeBreakpoints = harness.FromNative();
        int configurationDone = harness.Request("configurationDone");
        JsonObject nativeDone = harness.FromNative();
        harness.Native.Adapter.Write(new JsonObject { ["seq"] = 0, ["type"] = "response", ["request_seq"] = nativeBreakpoints["seq"]!.GetValue<int>(), ["success"] = true, ["command"] = "setBreakpoints", ["body"] = new JsonObject { ["breakpoints"] = new JsonArray() } });
        harness.Native.Adapter.Write(new JsonObject { ["seq"] = 0, ["type"] = "response", ["request_seq"] = nativeDone["seq"]!.GetValue<int>(), ["success"] = true, ["command"] = "configurationDone" });

        var received = new List<JsonObject> { initialized };
        while (received[^1]!["command"]?.GetValue<string>() != "configurationDone")
        {
            received.Add(harness.FromServer());
        }

        Assert.Equal("initialize", nativeInitialize["command"]!.GetValue<string>());
        Assert.Equal("launch", nativeLaunch["command"]!.GetValue<string>());
        Assert.Equal(Executable, nativeLaunch["arguments"]!["program"]!.GetValue<string>());
        Assert.Equal(["x"], nativeLaunch["arguments"]!["args"]!.AsArray().Select(a => a!.GetValue<string>()));
        Assert.Equal(breakpoints.ToJsonString(), nativeBreakpoints["arguments"]!.ToJsonString());
        Assert.Equal("configurationDone", nativeDone["command"]!.GetValue<string>());
        Assert.Equal(["initialize", "launch", "setBreakpoints", "configurationDone"], new[] { nativeInitialize, nativeLaunch, nativeBreakpoints, nativeDone }.Select(m => m["command"]!.GetValue<string>()));
        int[] nativeSequences = [.. new[] { nativeInitialize, nativeLaunch, nativeBreakpoints, nativeDone }.Select(m => m["seq"]!.GetValue<int>())];
        Assert.Equal(nativeSequences.Order(), nativeSequences);
        Assert.Equal(nativeSequences.Distinct().Count(), nativeSequences.Length);

        int[] clientSequences = [.. received.Select(m => m["seq"]!.GetValue<int>())];
        Assert.Equal(Enumerable.Range(clientSequences[0], clientSequences.Length), clientSequences);
        Assert.Equal(initialize, received[0]["request_seq"]!.GetValue<int>());
        Assert.Contains(received, m => m["event"]?.GetValue<string>() == "capabilities");
        Assert.Contains(received, m => m["event"]?.GetValue<string>() == "initialized");
        Assert.Equal(
            [launch, setBreakpoints, configurationDone],
            received.Where(m => m["type"]!.GetValue<string>() == "response" && m["command"]!.GetValue<string>() != "initialize").Select(m => m["request_seq"]!.GetValue<int>()));
        Assert.Equal(0, harness.Finish());
    }

    [Fact]
    public void GdbIsLaunchedWhenTheClientEndsItsConfiguration()
    {
        using var harness = new Harness(Built(), OnPath("gdb"));

        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        int launch = harness.Request("launch", Launch());
        JsonObject nativeInitialize = harness.FromNative();
        harness.Request("setBreakpoints", new JsonObject());
        JsonObject nativeBreakpoints = harness.FromNative();
        harness.Request("configurationDone");
        JsonObject nativeLaunch = harness.FromNative();
        JsonObject nativeDone = harness.FromNative();
        harness.Native.Adapter.Write(new JsonObject { ["seq"] = 1, ["type"] = "response", ["request_seq"] = nativeLaunch["seq"]!.GetValue<int>(), ["success"] = true, ["command"] = "launch" });
        JsonObject answered = harness.FromServer();
        while (answered["command"]?.GetValue<string>() != "launch")
        {
            answered = harness.FromServer();
        }

        Assert.Equal(["initialize", "setBreakpoints", "launch", "configurationDone"], new[] { nativeInitialize, nativeBreakpoints, nativeLaunch, nativeDone }.Select(m => m["command"]!.GetValue<string>()));
        Assert.Equal(launch, answered["request_seq"]!.GetValue<int>());
        Assert.Equal(Executable, nativeLaunch["arguments"]!["program"]!.GetValue<string>());
        Assert.Equal(["-i", "dap", "-cd", Directory, "-iex", "source " + GdbFormatter, Executable], harness.Started.Single().Arguments);
        Assert.Equal(0, harness.Finish());
    }

    [Theory]
    [InlineData("notStopped", true)]
    [InlineData("no such file", false)]
    public void OnlyANotStoppedAnswerOfGdbToTheConfigurationThatFollowsItsLaunchIsSuccess(string refusal, bool success)
    {
        using var harness = new Harness(Built(), OnPath("gdb"));

        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        harness.Request("launch", Launch());
        harness.FromNative();
        int configurationDone = harness.Request("configurationDone");
        harness.FromNative();
        JsonObject answer = harness.Refuse(harness.FromNative(), refusal);

        Assert.Equal(configurationDone, answer["request_seq"]!.GetValue<int>());
        Assert.Equal(success, answer["success"]!.GetValue<bool>());
        Assert.Equal(success ? null : refusal, answer["message"]?.GetValue<string>());
        Assert.Equal(0, harness.Finish());
    }

    [Fact]
    public void AConfigurationLldbRefusesReachesTheClientAsItCame()
    {
        using var harness = new Harness(Built(), OnPath("lldb-dap"));

        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        harness.Request("launch", Launch());
        harness.FromNative();
        harness.FromNative();
        int configurationDone = harness.Request("configurationDone");
        JsonObject answer = harness.Refuse(harness.FromNative(), "notStopped");

        Assert.Equal(configurationDone, answer["request_seq"]!.GetValue<int>());
        Assert.False(answer["success"]!.GetValue<bool>());
        Assert.Equal("notStopped", answer["message"]!.GetValue<string>());
        Assert.Equal(0, harness.Finish());
    }

    [Fact]
    public void ABuildErrorIsAnErrorResponseToTheLaunchWithItsDiagnostics()
    {
        string[] diagnostics = ["/work/app/Program.csz(3,9): error CD1001: no way", "/work/app/Program.csz(4,1): error CS0103: nothing"];
        using var harness = new Harness(new DebugBuild(false, diagnostics), OnPath("lldb-dap"));

        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        int launch = harness.Request("launch", Launch());
        var received = new List<JsonObject>();
        while (received.Count == 0 || received[^1]["type"]!.GetValue<string>() != "response")
        {
            received.Add(harness.FromServer());
        }

        JsonObject response = received[^1];
        Assert.False(response["success"]!.GetValue<bool>());
        Assert.Equal(launch, response["request_seq"]!.GetValue<int>());
        Assert.Equal("launch", response["command"]!.GetValue<string>());
        Assert.Equal(string.Join('\n', diagnostics), response["body"]!["error"]!["format"]!.GetValue<string>());
        Assert.All(diagnostics, line => Assert.Contains(received, m => m["event"]?.GetValue<string>() == "output" && m["body"]!["output"]!.GetValue<string>().Contains(line)));
        Assert.Empty(harness.Started);
        Assert.Equal(0, harness.Finish());
    }

    [Fact]
    public void WithoutAnyNativeDebuggerTheLaunchSaysWhatToInstall()
    {
        using var harness = new Harness(Built(), OnPath());

        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        harness.Request("launch", Launch());
        JsonObject response = harness.FromServer();

        Assert.False(response["success"]!.GetValue<bool>());
        Assert.Contains("install", response["message"]!.GetValue<string>());
        Assert.Empty(harness.Builder.Calls);
        Assert.Empty(harness.Started);
        Assert.Equal(0, harness.Finish());
    }

    [Fact]
    public void ATestIsBuiltAndLaunchedByItsName()
    {
        using var harness = new Harness(Built(), OnPath("lldb-dap"));

        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        harness.Request("launch", Launch(("test", "Sample.Pair.Second")));
        harness.FromNative();
        JsonObject nativeLaunch = harness.FromNative();

        Assert.Equal(("/work/app/app.csproj", "Sample.Pair.Second"), harness.Builder.Calls.Single());
        Assert.Equal(["--run", "Sample.Pair.Second"], nativeLaunch["arguments"]!["args"]!.AsArray().Select(a => a!.GetValue<string>()));
        Assert.Equal(0, harness.Finish());
    }

    [Fact]
    public void ARequestOfTheAdapterReachesTheClientAndItsAnswerComesBack()
    {
        using var harness = new Harness(Built(), OnPath("lldb-dap"));
        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        harness.Request("launch", Launch());
        harness.FromNative();
        harness.FromNative();

        harness.Native.Adapter.Write(new JsonObject { ["seq"] = 41, ["type"] = "request", ["command"] = "runInTerminal", ["arguments"] = new JsonObject { ["args"] = new JsonArray("a") } });
        JsonObject reverse = harness.FromServer();
        while (reverse["command"]?.GetValue<string>() != "runInTerminal")
        {
            reverse = harness.FromServer();
        }

        harness.Client.Write(new JsonObject { ["seq"] = 900, ["type"] = "response", ["request_seq"] = reverse["seq"]!.GetValue<int>(), ["success"] = true, ["command"] = "runInTerminal" });
        JsonObject answer = harness.FromNative();

        Assert.Equal(41, answer["request_seq"]!.GetValue<int>());
        Assert.Equal("runInTerminal", answer["command"]!.GetValue<string>());
        Assert.Equal(0, harness.Finish());
    }

    [Fact]
    public void DisconnectIsRelayedAndStopsTheAdapter()
    {
        using var harness = new Harness(Built(), OnPath("lldb-dap"));
        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        harness.Request("launch", Launch());
        harness.FromNative();
        harness.FromNative();

        Assert.Equal(0, harness.Finish());

        Assert.Equal("disconnect", harness.Disconnected!["command"]!.GetValue<string>());
        Assert.Equal([true], harness.Native.Stops);
    }

    [Fact]
    public async Task TheHarnessNeverWaitsForAThreadOfThePoolToServeTheSessionOrReadIt()
    {
        using var harness = new Harness(Built(), OnPath("lldb-dap"));
        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        harness.Request("launch", Launch());
        harness.FromNative();
        harness.FromNative();

        Assert.False(harness.ServedOnThreadPool);
        Assert.False(await Harness.OnOwnThread(() => Thread.CurrentThread.IsThreadPoolThread));
        Assert.Equal(0, harness.Finish());
    }

    [Fact]
    public void AMessageWrittenAfterTheAdaptersInputWasClosedIsDropped()
    {
        var pipe = new Pipe();
        var channel = new DapChannel(Stream.Null, pipe.Write);
        pipe.Write.Dispose();

        channel.Write(new JsonObject { ["seq"] = 1 });
    }

    [Fact]
    public void AMessageReadBeforeItsFlushAndThenClosedIsNotAFailure()
    {
        var stream = new ClosedAtFlushStream();

        new DapChannel(Stream.Null, stream).Write(new JsonObject { ["seq"] = 1 });

        Assert.Equal(1, new DapChannel(new MemoryStream(stream.ToArray()), Stream.Null).Read()!["seq"]!.GetValue<int>());
    }

    [Fact]
    public void TheEndOfTheClientsInputStopsTheAdapterAtOnce()
    {
        var harness = new Harness(Built(), OnPath("lldb-dap"));
        harness.Request("initialize", new JsonObject());
        harness.FromServer();
        harness.Request("launch", Launch());
        harness.FromNative();
        harness.FromNative();

        harness.Dispose();

        Assert.Equal([false], harness.Native.Stops);
    }
}
