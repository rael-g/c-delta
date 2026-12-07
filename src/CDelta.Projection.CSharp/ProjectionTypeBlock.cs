namespace CDelta.Projection.CSharp;

internal sealed class ProjectionTypeBlock(string kind, string name)
{
    public string Kind { get; } = kind;

    public string Name { get; } = name;

    public bool Surfaced { get; init; } = true;

    public List<string> SurfaceLines { get; } = [];

    public List<string> Source { get; } = [];
}
