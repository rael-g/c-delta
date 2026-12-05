namespace CDelta.Driver;

internal sealed class FileDirectives
{
    private const string Shebang = "#!";
    private const string Directive = "#:";
    private const string PackagePrefix = "#:package ";
    private const string ProjectPrefix = "#:project ";
    private const string PropertyPrefix = "#:property ";
    private const char Assignment = '=';
    private const char ListSeparator = ';';
    private const char VersionSeparator = '@';

    private static readonly string[] _listProperties = ["CSource", "CIncludeDir", "CDefine", "NativeLibrary", "NativePkgConfig"];

    private readonly string _path;
    private readonly string _newline;
    private readonly List<string> _lines;

    private FileDirectives(string path, string text)
    {
        _path = path;
        _newline = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        _lines = [.. text.Split(_newline)];
    }

    public static FileDirectives Load(string path) => new(path, File.ReadAllText(path));

    public static bool Holds(string property) => _listProperties.Contains(property);

    public void AddPackage(string name, string version) => Insert(PackagePrefix + name + VersionSeparator + version);

    public void AddProject(string relative) => Insert(ProjectPrefix + relative);

    public void AddEntry(string property, string value)
    {
        string prefix = PropertyPrefix + property + Assignment;
        int at = _lines.FindIndex(0, Header(), line => line.StartsWith(prefix, StringComparison.Ordinal));
        if (at < 0)
        {
            Insert(prefix + value);
        }
        else if (!Entries(_lines[at][prefix.Length..]).Contains(value))
        {
            _lines[at] += ListSeparator + value;
        }
    }

    public bool Remove(string dependency, string relative)
    {
        bool removed = false;
        for (int i = Header() - 1; i >= 0; i--)
        {
            string line = _lines[i].TrimEnd();
            if (line.StartsWith(PackagePrefix, StringComparison.Ordinal))
            {
                if (line[PackagePrefix.Length..].Trim().Split(VersionSeparator)[0] == dependency)
                {
                    _lines.RemoveAt(i);
                    removed = true;
                }
            }
            else if (line.StartsWith(ProjectPrefix, StringComparison.Ordinal))
            {
                if (Names(line[ProjectPrefix.Length..].Trim(), dependency, relative))
                {
                    _lines.RemoveAt(i);
                    removed = true;
                }
            }
            else if (line.StartsWith(PropertyPrefix, StringComparison.Ordinal))
            {
                int assigned = line.IndexOf(Assignment, StringComparison.Ordinal);
                if (assigned < 0 || !Holds(line[PropertyPrefix.Length..assigned].Trim()))
                {
                    continue;
                }

                List<string> entries = Entries(line[(assigned + 1)..]);
                if (entries.RemoveAll(entry => Names(entry, dependency, relative)) == 0)
                {
                    continue;
                }

                if (entries.Count == 0)
                {
                    _lines.RemoveAt(i);
                }
                else
                {
                    _lines[i] = line[..(assigned + 1)] + string.Join(ListSeparator, entries);
                }

                removed = true;
            }
        }

        return removed;
    }

    public void Save() => File.WriteAllText(_path, string.Join(_newline, _lines));

    private static bool Names(string value, string dependency, string relative)
    {
        string normalized = value.Replace('\\', '/').TrimEnd('/');
        return value == dependency || normalized == relative;
    }

    private static List<string> Entries(string list) => [.. list.Split(ListSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private int Header()
    {
        int at = _lines.Count > 0 && _lines[0].StartsWith(Shebang, StringComparison.Ordinal) ? 1 : 0;
        while (at < _lines.Count && _lines[at].StartsWith(Directive, StringComparison.Ordinal))
        {
            at++;
        }

        return at;
    }

    private void Insert(string line) => _lines.Insert(Header(), line);
}
