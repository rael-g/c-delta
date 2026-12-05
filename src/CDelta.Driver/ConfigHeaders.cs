using System.Text.RegularExpressions;
using CDelta.Diagnostics;

namespace CDelta.Driver;

internal static partial class ConfigHeaders
{
    private const string CMakeStyle = "CMake";
    private const string AutoconfStyle = "Autoconf";
    private const string ConfigDirectory = "config";
    private const char Assignment = '=';

    public static ProjectPlan? Generate(ProjectPlan plan, string intermediate, DiagnosticBag diagnostics)
    {
        if (plan.ConfigHeaders is not { Count: > 0 } headers)
        {
            return plan;
        }

        string directory = Path.Combine(intermediate, ConfigDirectory);
        foreach (ConfigHeader header in headers)
        {
            bool cmake = string.Equals(header.Style, CMakeStyle, StringComparison.OrdinalIgnoreCase);
            if (!cmake && !string.Equals(header.Style, AutoconfStyle, StringComparison.OrdinalIgnoreCase) || header.Header is null || !File.Exists(header.Template))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(plan.ProjectPath, 0, 0), new Note(null, "the CConfigHeader " + header.Template + " needs an existing template, a Style of CMake or Autoconf and a Header"));
                return null;
            }

            var filler = new Filler(Values(header.Values), header.Template, diagnostics);
            string[] lines = File.ReadAllLines(header.Template);
            string text = string.Concat(lines.Select((line, index) => (cmake ? filler.CMake(line, index + 1) : filler.Autoconf(line, index + 1)) + "\n"));
            if (filler.Failed)
            {
                return null;
            }

            string output = Path.Combine(directory, header.Header);
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            if (!File.Exists(output) || File.ReadAllText(output) != text)
            {
                File.WriteAllText(output, text);
            }
        }

        return plan with { IncludeDirectories = [directory, .. plan.IncludeDirectories] };
    }

    public static bool UsesCMake(string text) => text.Split('\n').Select(line => line.TrimEnd('\r')).Any(line => Define().IsMatch(line) || Boolean().IsMatch(line)) || Reference().IsMatch(text);

    public static IReadOnlyList<string> Names(IEnumerable<string> lines, bool cmake)
    {
        var names = new List<string>();
        foreach (string line in lines)
        {
            IEnumerable<string> found = !cmake ? Captured(Undefine().Match(line))
                : Boolean().Match(line) is { Success: true } boolean ? Captured(boolean)
                : Define().Match(line) is { Success: true } define ? Captured(define).Concat(Referenced(define.Groups[4].Value))
                : Referenced(line);
            names.AddRange(found.Where(name => !names.Contains(name)).ToList());
        }

        return names;
    }

    private static string[] Captured(Match match) => match.Success ? [match.Groups[3].Value] : [];

    private static IEnumerable<string> Referenced(string text) =>
        Reference().Matches(text).Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value);

    private static Dictionary<string, string> Values(string? list)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string pair in SourceGlob.Split(list))
        {
            int at = pair.IndexOf(Assignment);
            if (at >= 0)
            {
                values[pair[..at]] = pair[(at + 1)..];
            }
        }

        return values;
    }

    [GeneratedRegex(@"^(\s*)#(\s*)cmakedefine01\s+([A-Za-z_]\w*)\s*$")]
    private static partial Regex Boolean();

    [GeneratedRegex(@"^(\s*)#(\s*)cmakedefine\s+([A-Za-z_]\w*)(.*)$")]
    private static partial Regex Define();

    [GeneratedRegex(@"\$\{([A-Za-z_]\w*)\}|@([A-Za-z_]\w*)@")]
    private static partial Regex Reference();

    [GeneratedRegex(@"^(\s*)#(\s*)undef\s+([A-Za-z_]\w*)\s*$")]
    private static partial Regex Undefine();

    private sealed class Filler(Dictionary<string, string> values, string template, DiagnosticBag diagnostics)
    {
        public bool Failed { get; private set; }

        public string CMake(string line, int number)
        {
            Match boolean = Boolean().Match(line);
            if (boolean.Success)
            {
                string name = boolean.Groups[3].Value;
                return Directive(boolean) + "define " + name + (Value(name, number).Length > 0 ? " 1" : " 0");
            }

            Match define = Define().Match(line);
            if (define.Success)
            {
                string name = define.Groups[3].Value;
                return Value(name, number).Length > 0
                    ? Directive(define) + "define " + name + Substitute(define.Groups[4].Value, number)
                    : Undefined(name);
            }

            return Substitute(line, number);
        }

        public string Autoconf(string line, int number)
        {
            Match undefine = Undefine().Match(line);
            if (!undefine.Success)
            {
                return line;
            }

            string name = undefine.Groups[3].Value;
            string value = Value(name, number);
            return value.Length > 0 ? Directive(undefine) + "define " + name + " " + value : Undefined(name);
        }

        private static string Directive(Match match) => match.Groups[1].Value + "#" + match.Groups[2].Value;

        private static string Undefined(string name) => "/* #undef " + name + " */";

        private string Substitute(string text, int number) =>
            Reference().Replace(text, match => Value(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value, number));

        private string Value(string name, int number)
        {
            if (values.TryGetValue(name, out string? value))
            {
                return value;
            }

            Failed = true;
            diagnostics.Add(DiagnosticCode.CD0012, new Location(template, number, 1), new Note(null, name));
            return string.Empty;
        }
    }
}
