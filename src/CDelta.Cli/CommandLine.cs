namespace CDelta.Cli;

internal sealed record CommandLine(
    string Command,
    IReadOnlyList<string> Files,
    IReadOnlyList<string> ProgramArguments,
    string Target,
    string Mode,
    string? Output,
    string Toolchain,
    bool EmitC,
    string? DumpIr,
    bool Verbose,
    bool Time,
    IReadOnlyDictionary<string, string> BuildOptions,
    string? Filter = null,
    bool Library = false,
    string Color = "auto",
    string? SurfaceAction = null,
    string? Runner = null,
    bool List = false,
    bool Json = false,
    string? JunitReport = null,
    IReadOnlyDictionary<string, string>? Properties = null,
    string? Language = null,
    string? LanguageDirectory = null,
    string? DependencyFile = null)
{
    public const string CSharpLanguage = "csharp";

    public const string ZigLanguage = "zig";

    public const string Usage =
        "usage: cdc build [project.csproj or files.csz] | [solution or projects...]\n"
        + "       cdc ir [project or file] --stage lowered|instantiated|final\n"
        + "       cdc run [project or file] [-- args]\n"
        + "       cdc test [project or solution] [--filter text] [--target t] [--runner command]\n"
        + "                [--list] [--json] [--report junit file]\n"
        + "       cdc symbolize [report] --output dir\n"
        + "       cdc generate [project]\n"
        + "       cdc project [project] --surface | --check\n"
        + "       cdc project [project] --lang csharp|zig --out dir [--target t] [--check]\n"
        + "       cdc fmt [paths] [--check]\n"
        + "       cdc lsp\n"
        + "       cdc dap\n"
        + "       cdc cimport [project]\n"
        + "       cdc refasm [project] [-o file]\n"
        + "       cdc fetch [project]\n"
        + "       cdc host [project]\n"
        + "       cdc init [--lib]\n"
        + "       cdc toolchain [--target t] [--json] [--cmake]\n"
        + "       cdc cache [clean]\n"
        + "       cdc targets\n"
        + "       cdc cmake\n"
        + "       cdc version\n"
        + "       cdc add <dependency> [--system] [--project p | --file f.csz] [--linkage l] [--name n]\n"
        + "       cdc remove <name or path> [--project p | --file f.csz]\n"
        + "       cdc deps [project] [--json]\n"
        + "       cdc new <template> [-n name] [-o dir] [--project p]\n"
        + "       cdc recipe <name>\n"
        + "       cdc publish [project or solution] --target t [-o dir]\n"
        + "options: --target t --mode m -o path --emit-c --dump-ir stage --toolchain name --option name=value -p:name=value --verbose --time --color mode\n"
        + "         --dep-file path (build)";
}
