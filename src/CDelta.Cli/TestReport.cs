using System.Globalization;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using CDelta.Driver;

namespace CDelta.Cli;

internal sealed record TestOutput(bool List, bool Json, string? JunitPath);

internal enum TestOutcome
{
    Passed,
    Failed,
    Skipped,
    NotRun,
}

internal sealed record TestResult(string Name, TestOutcome Outcome, string Output, TimeSpan Duration);

/// <summary>The forms in which <c>cdc test</c> reports: text lines, JSON events and a JUnit file.</summary>
internal static class TestReport
{
    private const char NameSeparator = '.';
    private const char CaseStart = '(';
    private const string SuiteName = "testsuite";
    private const string CaseName = "testcase";
    private const string FailureName = "failure";
    private const string SkippedName = "skipped";

    public static string Listing(string name, TestLocation location) =>
        new JsonObject { ["name"] = name, ["file"] = location.File, ["line"] = location.Line }.ToJsonString();

    public static string Started(string name) => new JsonObject { ["event"] = "start", ["name"] = name }.ToJsonString();

    public static string Ended(TestResult result) => new JsonObject
    {
        ["event"] = "end",
        ["name"] = result.Name,
        ["outcome"] = Outcome(result.Outcome),
        ["output"] = result.Output,
        ["durationMs"] = (long)result.Duration.TotalMilliseconds,
    }.ToJsonString();

    public static string Summary(int passed, int failed, int skipped, int notRun) => new JsonObject
    {
        ["event"] = "summary",
        ["passed"] = passed,
        ["failed"] = failed,
        ["skipped"] = skipped,
        ["notRun"] = notRun,
    }.ToJsonString();

    public static string Line(TestResult result) => result.Outcome switch
    {
        TestOutcome.Passed => "ok " + result.Name + "\n",
        TestOutcome.Failed => "fail " + result.Name + "\n" + result.Output,
        TestOutcome.Skipped => "skip " + result.Name + "\n",
        _ => string.Empty,
    };

    public static string Totals(int passed, int failed, int skipped, int notRun) =>
        passed + " passed, " + failed + " failed"
        + (skipped > 0 ? ", " + skipped + " skipped" : string.Empty)
        + (notRun > 0 ? ", " + notRun + " not run" : string.Empty);

    public static string Junit(string package, IReadOnlyList<TestResult> results)
    {
        var suite = new XElement(
            SuiteName,
            new XAttribute("name", package),
            new XAttribute("tests", results.Count),
            new XAttribute("failures", results.Count(result => result.Outcome == TestOutcome.Failed)),
            new XAttribute("skipped", results.Count(result => result.Outcome is TestOutcome.Skipped or TestOutcome.NotRun)),
            new XAttribute("time", Seconds(TimeSpan.FromTicks(results.Sum(result => result.Duration.Ticks)))));
        foreach (TestResult result in results)
        {
            int cut = result.Name.IndexOf(CaseStart, StringComparison.Ordinal);
            int dot = (cut < 0 ? result.Name : result.Name[..cut]).LastIndexOf(NameSeparator);
            var element = new XElement(
                CaseName,
                new XAttribute("classname", dot < 0 ? string.Empty : result.Name[..dot]),
                new XAttribute("name", result.Name[(dot + 1)..]),
                new XAttribute("time", Seconds(result.Duration)));
            if (result.Outcome == TestOutcome.Failed)
            {
                element.Add(new XElement(FailureName, new XAttribute("message", "failed"), XmlText(result.Output)));
            }
            else if (result.Outcome is TestOutcome.Skipped or TestOutcome.NotRun)
            {
                element.Add(new XElement(SkippedName));
            }

            suite.Add(element);
        }

        return new XDocument(new XDeclaration("1.0", "utf-8", null), suite).ToString();
    }

    private static string Outcome(TestOutcome outcome) => outcome switch
    {
        TestOutcome.Passed => "passed",
        TestOutcome.Failed => "failed",
        TestOutcome.Skipped => "skipped",
        _ => "notRun",
    };

    private static string Seconds(TimeSpan time) => time.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture);

    private static string XmlText(string text) => new([.. text.Where(character => XmlConvertable(character))]);

    private static bool XmlConvertable(char character) => character is '\t' or '\n' or '\r' || character >= ' ';
}
