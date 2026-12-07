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
        "usage: cdc <build|run|test|cimport> <project.csproj or files.cs> [--filter text] [--runner command] [--target t] [--mode m] [-o path] [--emit-c] [--dump-ir stage] "
        + "[--toolchain name] [--option name=value] [--verbose] [--time] [--color mode] [-- args]\n"
        + "       cdc lsp\n"
        + "       cdc init [--lib]\n"
        + "       cdc symbolize [report] --output dir\n"
        + "       cdc fetch [project]\n"
        + "       cdc generate [project]\n"
        + "       cdc project [project] --surface | --check\n"
        + "       cdc refasm [project] [-o file]\n"
        + "       cdc publish [project] --target t [-o dir]\n"
        + "       cdc recipe <name>\n"
        + "       cdc add <dependency> [--system] [--project p | --file f.cs] [--linkage l] [--name n]\n"
        + "       cdc remove <name or path> [--project p | --file f.cs]";
}
