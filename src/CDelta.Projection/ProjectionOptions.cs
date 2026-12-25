namespace CDelta.Projection;

public readonly record struct ProjectedType(string Type, string Path, int Line);

public sealed class ProjectionOptions
{
    public const int KindCount = 5;

    public List<string> Prefixes { get; } = [];

    public bool HasPrefixes { get; set; }

    public CaseStyle[] Styles { get; } = [CaseStyle.Pascal, CaseStyle.Pascal, CaseStyle.Pascal, CaseStyle.Pascal, CaseStyle.Camel];

    public Dictionary<string, string> Names { get; } = [];

    public bool RestylesNames { get; set; }

    public Dictionary<string, ProjectedType> Types { get; } = [];

    public HashSet<string> Free { get; } = [];

    public HashSet<string> Skip { get; } = [];

    public string Library { get; set; } = string.Empty;

    public Dictionary<string, string> Unavailable { get; } = [];

    public Dictionary<string, string> ExternalEnums { get; } = [];

    public string? RefusalOf(string key) => Skip.Contains(key) ? ProjectionAnalyzer.ReasonSkip : Unavailable.GetValueOrDefault(key);

    public CaseStyle StyleOf(NameKind kind) => Styles[(int)kind];
}
