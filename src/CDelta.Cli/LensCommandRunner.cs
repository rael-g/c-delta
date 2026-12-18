using System.Text.Json.Nodes;
using CDelta.Editor.Protocol;

namespace CDelta.Cli;

/// <summary>Runs the commands of the code lenses: <c>cdc run</c> and <c>cdc test</c> here, a debug session by the client.</summary>
internal sealed class LensCommandRunner(Func<IReadOnlyList<string>, string, Action<string>, int> start)
{
    private const string RunVerb = "run";
    private const string TestVerb = "test";
    private const string FilterOption = "--filter";
    private const int ProgramPosition = 0;
    private const int TestPosition = 1;

    public static bool Handles(string command) => command is LensCommands.Run or LensCommands.Debug or LensCommands.Test or LensCommands.DebugTest;

    /// <summary>The result of the command, or an <see cref="ArgumentException"/> when its arguments are not those the lenses give.</summary>
    public JsonObject Execute(string command, JsonArray? arguments, Action<string> output)
    {
        bool tests = command is LensCommands.Test or LensCommands.DebugTest;
        string program = Argument(arguments, ProgramPosition) ?? throw new ArgumentException($"{command} needs the project or file as its first argument");
        string? test = tests ? Argument(arguments, TestPosition) ?? throw new ArgumentException($"{command} needs the name of a test as its second argument") : null;
        if (command is LensCommands.Debug or LensCommands.DebugTest)
        {
            var session = new JsonObject { ["program"] = program };
            if (test is not null)
            {
                session["test"] = test;
            }

            return new JsonObject { ["debug"] = session };
        }

        string directory = Directory.Exists(program) ? program : Path.GetDirectoryName(Path.GetFullPath(program))!;
        IReadOnlyList<string> commandLine = test is null ? [RunVerb, program] : [TestVerb, program, FilterOption, test];
        return new JsonObject { ["exitCode"] = start(commandLine, directory, output) };
    }

    private static string? Argument(JsonArray? arguments, int position) =>
        arguments is not null && position < arguments.Count && arguments[position] is JsonValue value && value.TryGetValue(out string? text) && text.Length > 0 ? text : null;
}
