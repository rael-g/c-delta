using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class DependencyCommand
{
    private const int Success = 0;
    private const int Failure = 1;
    private const int InvalidInvocation = 2;
    private const string AddName = "add";
    private const string LinkageOption = "--linkage";
    private const string NameOption = "--name";
    private const string SystemOption = "--system";

    private static readonly string[] _linkages = ["Static", "Dynamic", "System"];

    public static int Run(IProcessRunner runner, string[] args, string directory)
    {
        bool adding = args[0] == AddName;
        string? dependency = null;
        string? linkage = null;
        string? name = null;
        bool system = false;
        for (int i = 1; i < args.Length; i++)
        {
            string argument = args[i];
            bool valued = i + 1 < args.Length;
            if (adding && argument == LinkageOption && valued && _linkages.Contains(args[i + 1]))
            {
                linkage = args[++i];
            }
            else if (adding && argument == NameOption && valued)
            {
                name = args[++i];
            }
            else if (adding && argument == SystemOption && valued && dependency is null)
            {
                system = true;
                dependency = args[++i];
            }
            else if (!argument.StartsWith('-') && dependency is null)
            {
                dependency = argument;
            }
            else
            {
                return Usage();
            }
        }

        if (dependency is null)
        {
            return Usage();
        }

        var editor = new DependencyEditor(runner, Environment.GetEnvironmentVariable, PathSearch.Find);
        bool done = adding ? editor.Add(directory, dependency, system, linkage, name) : editor.Remove(directory, dependency);
        foreach (CDelta.Diagnostics.Diagnostic item in editor.Diagnostics.Items)
        {
            Console.Error.WriteLine(DiagnosticFormatter.Format(item));
        }

        return done ? Success : Failure;
    }

    private static int Usage()
    {
        Console.Error.WriteLine(CommandLine.Usage);
        return InvalidInvocation;
    }
}
