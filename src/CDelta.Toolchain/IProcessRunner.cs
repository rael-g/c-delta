namespace CDelta.Toolchain;

public interface IProcessRunner
{
    ToolResult Run(string executable, IReadOnlyList<string> arguments);

    ToolResult Run(string executable, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment) => Run(executable, arguments);
}
