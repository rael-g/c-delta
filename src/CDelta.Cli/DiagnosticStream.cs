using System.Text.RegularExpressions;

namespace CDelta.Cli;

internal static partial class DiagnosticStream
{
    private const string Always = "always";
    private const string Never = "never";
    public const string Automatic = "auto";
    private const string Reset = "\u001b[0m";
    private const string Red = "\u001b[31m";
    private const string Yellow = "\u001b[33m";
    private const string ErrorWord = "error";

    [GeneratedRegex(@"(?m)^(?<where>(?:.+?\([0-9]+,[0-9]+\)|cdc): )(?<severity>error|warning)(?= )")]
    private static partial Regex Severity();

    public static string Mode { get; set; } = Automatic;

    public static bool IsMode(string mode) => mode is Always or Never or Automatic;

    public static void Write(IEnumerable<string> messages)
    {
        bool colored = Mode == Always || (Mode == Automatic && !Console.IsErrorRedirected);
        foreach (string message in messages)
        {
            Console.Error.WriteLine(colored ? Colored(message) : message);
        }
    }

    private static string Colored(string message) => Severity().Replace(
        message,
        match => match.Groups["where"].Value + (match.Groups["severity"].Value == ErrorWord ? Red : Yellow) + match.Groups["severity"].Value + Reset);
}
