namespace CDelta.Driver;

public static class HostKind
{
    public const string Project = "project";
    public const string Package = "package";
    public const string Source = "source";
    public const string Native = "native";
}

public sealed record HostReference(string Kind, string Name, string? Path, SourceReference? Source = null);

public sealed record HostTool(string Name, ProjectPlan? Plan);
