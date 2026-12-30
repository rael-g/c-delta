using System.Formats.Tar;
using System.IO.Compression;
using System.Text;

namespace CDelta.Cli.Tests;

[Collection("console")]
public sealed class PublishCommandTests
{
    private const int Success = 0;
    private const string Target = "x86_64-linux-gnu";

    [Fact]
    public void AProgramIsPublishedWithItsLicensesAndItsReportIsSymbolized()
    {
        using var workspace = new Workspace();
        string directory = workspace.CopyCase("publish");
        string output = workspace.Join("linux");

        CliResult published = Cli.RunIn(directory, "publish", "app/app.csproj", "--target", Target, "-o", output);

        Assert.True(published.Status == Success, published.Error);
        string name = "app-2.1.0-" + Target;
        List<string> entries = Entries(Path.Combine(output, name + ".tar.gz"));
        Assert.Contains(name + "/app", entries);
        Assert.Contains(name + "/licenses/app/LICENSE", entries);
        Assert.Contains(name + "/licenses/base/NOTICE.txt", entries);
        Assert.True(File.Exists(Path.Combine(output, "app.symbols")));

        string report = workspace.Write("report", Report(Path.Combine(output, "app")));
        CliResult resolved = Cli.RunIn(directory, "symbolize", report, "--output", output);

        Assert.True(resolved.Status == Success, resolved.Error);
        Assert.Contains("Program.csz:7", resolved.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ALibraryIsPublishedAsAnArchiveWithNoSymbols()
    {
        using var workspace = new Workspace();
        string directory = workspace.CopyCase("publish");
        string output = workspace.Join("library");

        CliResult published = Cli.RunIn(directory, "publish", "base/base.csproj", "--target", Target, "-o", output);

        Assert.True(published.Status == Success, published.Error);
        List<string> entries = Entries(Path.Combine(output, "base-1.0.0-" + Target + ".tar.gz"));
        Assert.Contains("base-1.0.0-" + Target + "/lib/libbase.a", entries);
        Assert.DoesNotContain(entries, entry => entry.EndsWith(".symbols", StringComparison.Ordinal));
    }

    private static string Report(string binary)
    {
        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(binary) { UseShellExecute = false, RedirectStandardError = true })!;
        string errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        return errors;
    }

    private static List<string> Entries(string archive)
    {
        using FileStream file = File.OpenRead(archive);
        using var unzipped = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new TarReader(unzipped);
        var entries = new List<string>();
        while (reader.GetNextEntry() is { } entry)
        {
            entries.Add(entry.Name);
        }

        return entries;
    }
}
