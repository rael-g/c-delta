namespace CDelta.Driver;

public sealed class StackSymbols
{
    public const string Extension = ".symbols";

    private const string Header = "cdelta-symbols 1 ";
    private const string Hidden = "hidden";
    private const char Separator = '\t';
    private const int Fields = 3;

    private readonly Dictionary<string, (bool Hidden, string Name)> _functions;

    private StackSymbols(string binary, string identifier, Dictionary<string, (bool Hidden, string Name)> functions)
    {
        Binary = binary;
        Identifier = identifier;
        _functions = functions;
    }

    public string Binary { get; }

    public string Identifier { get; }

    public static void Write(string path, string identifier, string functions) =>
        File.WriteAllText(path, Header + identifier + "\n" + functions);

    public static StackSymbols? Read(string path, string binary)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        string[] lines = File.ReadAllLines(path);
        if (lines.Length == 0 || !lines[0].StartsWith(Header, StringComparison.Ordinal))
        {
            return null;
        }

        var functions = new Dictionary<string, (bool, string)>(StringComparer.Ordinal);
        foreach (string line in lines.Skip(1))
        {
            string[] fields = line.Split(Separator, Fields);
            if (fields.Length == Fields)
            {
                functions[fields[0]] = (fields[1] == Hidden, fields[2]);
            }
        }

        return new StackSymbols(binary, lines[0][Header.Length..], functions);
    }

    public bool TryFind(string function, out bool hidden, out string name)
    {
        bool found = _functions.TryGetValue(function, out (bool Hidden, string Name) entry);
        (hidden, name) = entry;
        return found;
    }
}
