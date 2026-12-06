namespace CDelta.Projection;

public sealed class ProjectionOptions
{
    public const int KindCount = 5;

    public List<string> Prefixes { get; } = [];

    public bool HasPrefixes { get; set; }

    public CaseStyle[] Styles { get; } = [CaseStyle.Pascal, CaseStyle.Pascal, CaseStyle.Pascal, CaseStyle.Pascal, CaseStyle.Camel];

    public Dictionary<string, string> Names { get; } = [];

    public HashSet<string> Free { get; } = [];

    public HashSet<string> Skip { get; } = [];

    public CaseStyle StyleOf(NameKind kind) => Styles[(int)kind];
}
