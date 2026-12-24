using CDelta.Driver;

namespace CDelta.Cli;

internal static class CommandLineParser
{
    private const string ProgramArgumentsSeparator = "--";
    private const string DefaultTarget = "native";
    private const string DefaultMode = "Debug";
    private const string DefaultToolchain = "auto";
    private const string ShortPropertyPrefix = "-p:";
    private const string LongPropertyPrefix = "--property:";

    public static CommandLine? Parse(string[] args)
    {
        if (args.Length == 0 || args[0] is not ("build" or "ir" or "run" or "cimport" or "test" or "init" or "symbolize" or "fetch" or "host" or "refasm" or "publish" or "generate" or "project"))
        {
            return null;
        }

        bool testing = args[0] == "test";
        bool initializing = args[0] == "init";
        bool symbolizing = args[0] == "symbolize";
        bool projecting = args[0] == "project";
        bool printingIr = args[0] == "ir";
        string? surfaceAction = null;
        string? language = null;
        string? languageDirectory = null;

        var files = new List<string>();
        var programArguments = new List<string>();
        string target = DefaultTarget;
        string mode = DefaultMode;
        string? output = null;
        string toolchain = DefaultToolchain;
        string? dumpIr = null;
        bool emitC = false;
        bool verbose = false;
        bool time = false;
        string? dependencyFile = null;
        bool library = false;
        string? filter = null;
        string? runner = null;
        bool list = false;
        bool json = false;
        string? junit = null;
        string color = DiagnosticStream.Automatic;
        var buildOptions = new Dictionary<string, string>();
        var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (int i = 1; i < args.Length; i++)
        {
            string argument = args[i];
            if (initializing && argument != "--lib")
            {
                return null;
            }

            if (symbolizing && argument.StartsWith('-') && argument != "--output")
            {
                return null;
            }

            switch (argument)
            {
                case "--output" when symbolizing:
                    if (i + 1 >= args.Length)
                    {
                        return null;
                    }

                    output = args[++i];
                    break;
                case "--lib" when initializing:
                    library = true;
                    break;
                case "--filter" when testing:
                    if (i + 1 >= args.Length)
                    {
                        return null;
                    }

                    filter = args[++i];
                    break;
                case "--runner" when testing:
                    if (i + 1 >= args.Length)
                    {
                        return null;
                    }

                    runner = args[++i];
                    break;
                case "--list" when testing:
                    list = true;
                    break;
                case "--json" when testing:
                    json = true;
                    break;
                case "--report" when testing:
                    if (i + 2 >= args.Length || args[i + 1] != "junit" || junit is not null)
                    {
                        return null;
                    }

                    junit = args[i + 2];
                    i += 2;
                    break;
                case ProgramArgumentsSeparator:
                    programArguments.AddRange(args[(i + 1)..]);
                    i = args.Length;
                    break;
                case "--surface" or "--check" when projecting:
                    if (surfaceAction is not null)
                    {
                        return null;
                    }

                    surfaceAction = argument;
                    break;
                case "--lang" when projecting:
                    if (i + 1 >= args.Length || language is not null || args[i + 1] is not (CommandLine.CSharpLanguage or CommandLine.ZigLanguage))
                    {
                        return null;
                    }

                    language = args[++i];
                    break;
                case "--out" when projecting:
                    if (i + 1 >= args.Length || languageDirectory is not null)
                    {
                        return null;
                    }

                    languageDirectory = args[++i];
                    break;
                case "--stage" when printingIr:
                    if (i + 1 >= args.Length || dumpIr is not null)
                    {
                        return null;
                    }

                    dumpIr = args[++i];
                    break;
                case var property when property.StartsWith(ShortPropertyPrefix, StringComparison.Ordinal) || property.StartsWith(LongPropertyPrefix, StringComparison.Ordinal):
                    string assignment = property[(property.IndexOf(':', StringComparison.Ordinal) + 1)..];
                    int equals = assignment.IndexOf('=', StringComparison.Ordinal);
                    if (equals <= 0)
                    {
                        return null;
                    }

                    properties[assignment[..equals]] = assignment[(equals + 1)..];
                    break;
                case "--emit-c":
                    emitC = true;
                    break;
                case "--verbose":
                    verbose = true;
                    break;
                case "--time":
                    time = true;
                    break;
                case "--dep-file" when args[0] == "build":
                    if (i + 1 >= args.Length || dependencyFile is not null)
                    {
                        return null;
                    }

                    dependencyFile = args[++i];
                    break;
                case "--target" or "--mode" or "-o" or "--dump-ir" or "--toolchain" or "--option" or "--color":
                    if (i + 1 >= args.Length)
                    {
                        return null;
                    }

                    string value = args[++i];
                    switch (argument)
                    {
                        case "--target":
                            target = value;
                            break;
                        case "--mode":
                            mode = value;
                            break;
                        case "-o":
                            output = value;
                            break;
                        case "--dump-ir":
                            dumpIr = value;
                            break;
                        case "--color":
                            if (!DiagnosticStream.IsMode(value))
                            {
                                return null;
                            }

                            color = value;
                            break;
                        case "--toolchain":
                            toolchain = value;
                            break;
                        case "--option":
                            int separator = value.IndexOf('=', StringComparison.Ordinal);
                            if (separator <= 0)
                            {
                                return null;
                            }

                            buildOptions[value[..separator]] = value[(separator + 1)..];
                            break;
                    }

                    break;
                default:
                    if (argument.StartsWith('-'))
                    {
                        return null;
                    }

                    files.Add(argument);
                    break;
            }
        }

        if (printingIr && dumpIr is not ("lowered" or "instantiated" or "final"))
        {
            return null;
        }

        bool fetching = args[0] is "fetch" or "host";
        bool referencing = args[0] == "refasm";
        bool publishing = args[0] == "publish";
        if (publishing && target == DefaultTarget)
        {
            return null;
        }

        bool generating = args[0] == "generate";
        if ((testing || fetching || referencing || publishing || generating || projecting) && files.Count == 0 && Directory.GetFiles(Directory.GetCurrentDirectory(), "*.csproj") is [var only])
        {
            files.Add(only);
        }

        if (projecting && !ProjectActionIsComplete(surfaceAction, language, languageDirectory))
        {
            return null;
        }

        if ((fetching || referencing || generating || projecting) && (files.Count > 1 || files.Any(file => !file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))))
        {
            return null;
        }

        if (publishing && files.Any(file => !file.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase) && !SolutionFile.IsSolution(file)))
        {
            return null;
        }

        if (symbolizing)
        {
            if (output is null || files.Count > 1)
            {
                return null;
            }
        }
        else if (files.Count == 0 && !initializing)
        {
            return null;
        }

        if (dependencyFile is not null && ProjectSetCommand.Applies(files))
        {
            return null;
        }

        return new CommandLine(printingIr ? "build" : args[0], files, programArguments, target, mode, output, toolchain, emitC, dumpIr, verbose, time, buildOptions, filter, library, color, surfaceAction, runner, list, json, junit, properties, language, languageDirectory, dependencyFile);
    }

    private static bool ProjectActionIsComplete(string? surfaceAction, string? language, string? directory) =>
        language is null
            ? surfaceAction is not null && directory is null
            : directory is not null && surfaceAction is null or ProjectCommand.CheckFlag;
}
