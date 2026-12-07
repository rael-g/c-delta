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
    string? Runner = null)
{
    public const string Usage =
        "usage: cdc build [project.csproj or files.cs]\n"
        + "       cdc run [project or file] [-- args]\n"
        + "       cdc test [project] [--filter text] [--target t] [--runner command] [--list] [--json] [--report junit file]\n"
        + "       cdc symbolize [report] --output dir\n"
        + "       cdc generate [project]\n"
        + "       cdc project [project] --surface | --check\n"
        + "       cdc lsp\n"
        + "       cdc cimport [project]\n"
        + "       cdc refasm [project] [-o file]\n"
        + "       cdc fetch [project]\n"
        + "       cdc ir [project] --stage lowered or instantiated or final\n"
        + "       cdc fmt [paths] [--check]\n"
        + "       cdc fix --edition <n> [project]\n"
        + "       cdc init [--lib] [--from file.cs]\n"
        + "       cdc targets\n"
        + "       cdc toolchain [--target t] [--json]\n"
        + "       cdc <file.cs> [args]\n"
        + "       cdc cmake\n"
        + "       cdc version\n"
        + "       cdc toolchain install <target>\n"
        + "       cdc add <dependency> [--system] [--project p | --file f.cs] [--linkage l] [--name n]\n"
        + "       cdc remove <name or path> [--project p | --file f.cs]\n"
        + "       cdc deps [project]\n"
        + "       cdc recipe <name>\n"
        + "       cdc publish [project] --target t [-o dir]\n"
        + "options: --target t --mode m -o path --emit-c --dump-ir stage --toolchain name --option name=value --verbose --time --color mode";
}
