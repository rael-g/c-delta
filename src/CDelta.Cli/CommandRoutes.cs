using CDelta.Diagnostics;

namespace CDelta.Cli;

internal enum Route
{
    Own,
    Wrapped,
    Refused,
    Unknown,
}

internal static class CommandRoutes
{
    private const string HelpOption = "--help";
    private const string InfoOption = "--info";
    private const string ListName = "list";
    private const string PackageName = "package";
    private const string NewName = "new";
    private const string DepsName = "deps";
    private const string SdkName = "sdk";
    private const string CheckName = "check";
    private const string SourceExtension = ".csz";
    private const string UnknownTemplateReason = "a template of a .NET application type produces no CΔ project";

    private static readonly HashSet<string> _own =
    [
        "build", "ir", "run", "cimport", "test", "init", "symbolize", "fetch", "host", "refasm", "publish", "generate", "project",
        "fmt", "format", "lsp", "dap", "recipe", "toolchain", "cache", "targets", "cmake", "version", "add", "remove", "help", "pack", "clean", "restore",
    ];

    private static readonly HashSet<string> _wrapped = ["sln", "nuget", "tool", "msbuild"];

    private static readonly HashSet<string> _ownTemplates = ["console", "classlib", "test"];

    private static readonly HashSet<string> _wrappedTemplates =
        ["editorconfig", "gitignore", "sln", "globaljson", "nugetconfig", "buildprops", "buildtargets", "tool-manifest"];

    private static readonly HashSet<string> _listings = ["--outdated", "--vulnerable", "--deprecated"];

    private static readonly Dictionary<string, string> _refusedReasons = new()
    {
        ["workload"] = "CΔ installs toolchains with `cdc toolchain install`",
        ["dev-certs"] = "it belongs to ASP.NET applications",
        ["user-secrets"] = "it belongs to ASP.NET applications",
        ["store"] = "CΔ has no runtime store",
        ["build-server"] = "CΔ has no build server",
    };

    public static Route Of(IReadOnlyList<string> args)
    {
        if (args.Count == 0)
        {
            return Route.Unknown;
        }

        if (args.Count > 1 && args[^1] == HelpOption)
        {
            return Of([.. args.Take(args.Count - 1)]);
        }

        string first = args[0];
        if (_refusedReasons.ContainsKey(first))
        {
            return Route.Refused;
        }

        if (first == NewName)
        {
            return args.Count < 2 ? Route.Unknown
                : _ownTemplates.Contains(args[1]) ? Route.Own
                : _wrappedTemplates.Contains(args[1]) ? Route.Wrapped
                : args[1].StartsWith('-') ? Route.Unknown
                : Route.Refused;
        }

        if (first == SdkName)
        {
            return args.Count > 1 && args[1] == CheckName ? Route.Wrapped : Route.Unknown;
        }

        if (first == DepsName)
        {
            return args.Count > 1 && _listings.Contains(args[1]) ? Route.Wrapped : Route.Own;
        }

        if (_wrapped.Contains(first))
        {
            return Route.Wrapped;
        }

        if (first == InfoOption || _own.Contains(first) || first.EndsWith(SourceExtension, StringComparison.Ordinal))
        {
            return Route.Own;
        }

        return Route.Unknown;
    }

    public static IReadOnlyList<string> DotnetArguments(IReadOnlyList<string> args) =>
        args[0] == DepsName ? [ListName, PackageName, .. args.Skip(1)] : args;

    public static Diagnostic Refusal(IReadOnlyList<string> args)
    {
        string reason = args[0] == NewName ? UnknownTemplateReason : _refusedReasons[args[0]];
        return new Diagnostic(DiagnosticCode.CD0016, new Location(Location.Tool, 0, 0), [new Note(null, "dotnet " + string.Join(' ', args.Take(args[0] == NewName ? 2 : 1)) + ": " + reason)]);
    }
}
