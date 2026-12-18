using System.Text.Json.Nodes;

namespace CDelta.Cli;

/// <summary>What <c>cdc dap</c> asks of the native adapter in place of the client's <c>launch</c>.</summary>
internal static class LaunchTranslation
{
    private const string FormatterModule = "cdelta_formatters";
    private const string RunOption = "--run";
    private static readonly HashSet<string> _own = new(StringComparer.Ordinal)
    {
        "program", "test", "debugger", "args", "cwd", "env", "stopOnEntry", "initCommands", "type", "request", "name",
    };

    /// <summary>The program arguments of the debuggee: those of the client, or the filter of one test.</summary>
    public static IReadOnlyList<string> ProgramArguments(JsonObject client, string? test) =>
        test is null ? Strings(client["args"]) : [RunOption, test];

    public static JsonObject Translate(NativeDebugger debugger, JsonObject client, string executable, IReadOnlyList<string> arguments, string directory, string? formatter)
    {
        var native = new JsonObject();
        foreach ((string key, JsonNode? value) in client)
        {
            if (!_own.Contains(key))
            {
                native[key] = value?.DeepClone();
            }
        }

        native["program"] = executable;
        native["args"] = new JsonArray([.. arguments.Select(argument => (JsonNode)argument)]);
        native["cwd"] = client["cwd"]?.GetValue<string>() ?? directory;
        bool stop = client["stopOnEntry"]?.GetValue<bool>() ?? false;
        JsonObject environment = client["env"] as JsonObject ?? [];
        if (debugger == NativeDebugger.Lldb)
        {
            native["stopOnEntry"] = stop;
            native["env"] = new JsonArray([.. environment.Select(pair => (JsonNode)(pair.Key + "=" + pair.Value?.ToString()))]);
            var commands = new JsonArray();
            if (formatter is not null)
            {
                commands.Add(LoadLldbFormatter(formatter));
            }

            foreach (JsonNode? command in client["initCommands"] as JsonArray ?? [])
            {
                commands.Add(command?.DeepClone());
            }

            native["initCommands"] = commands;
        }
        else
        {
            native["stopAtBeginningOfMainSubprogram"] = stop;
            native["env"] = environment.DeepClone();
        }

        return native;
    }

    /// <summary>The command line of <c>gdb</c> that starts its adapter, with the program loaded and the formatter sourced.</summary>
    public static IReadOnlyList<string> GdbArguments(string executable, string directory, string? formatter)
    {
        List<string> arguments = ["-i", "dap", "-cd", directory];
        if (formatter is not null)
        {
            arguments.AddRange(["-iex", "source " + formatter]);
        }

        arguments.Add(executable);
        return arguments;
    }

    public static string LoadLldbFormatter(string file) =>
        "script import importlib.util, sys; "
        + $"spec = importlib.util.spec_from_file_location('{FormatterModule}', '{file.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("'", "\\'", StringComparison.Ordinal)}'); "
        + "module = importlib.util.module_from_spec(spec); sys.modules[spec.name] = module; spec.loader.exec_module(module); "
        + "module.__lldb_init_module(lldb.debugger, globals())";

    private static List<string> Strings(JsonNode? node) =>
        node is JsonArray array ? [.. array.Select(item => item?.GetValue<string>() ?? string.Empty)] : [];
}
