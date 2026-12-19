namespace CDelta.Driver;

internal sealed class CarriedPackages
{
    private readonly Dictionary<string, (int Distance, string Project, string Version)> _chosen = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> Paths { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> Versions { get; } = new(StringComparer.OrdinalIgnoreCase);

    public string? Offer(string id, string project, string version, int distance)
    {
        if (!_chosen.TryGetValue(id, out (int Distance, string Project, string Version) held) || distance < held.Distance)
        {
            Choose(id, project, version, distance);
            return null;
        }

        if (distance == held.Distance && !string.Equals(project, held.Project, StringComparison.Ordinal))
        {
            return id + " " + held.Version + " and " + id + " " + version + " are at the same distance from the roots";
        }

        return null;
    }

    private void Choose(string id, string project, string version, int distance)
    {
        _chosen[id] = (distance, project, version);
        Paths[id] = project;
        Versions[id] = version;
    }
}
