using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Ir;

namespace CDelta.Projection.Tests;

public sealed class OptionsTests
{
    private static ProjectionOptions Parse(string text, DiagnosticBag diagnostics, string[]? defaults = null)
    {
        CImportResult import = Fixtures.Sqlite.Import();
        return ProjectionOptionsParser.Parse("sqlite.projection", text, import.Module, Imports.Constants(import), defaults ?? [], diagnostics);
    }

    [Fact]
    public void ParsesEveryOption()
    {
        var diagnostics = new DiagnosticBag();
        ProjectionOptions options = Parse("# comment\nprefix sqlite3_ SQLITE_\ncase parameters keep\ncase functions camel\nname sqlite3_open Create\nfree sqlite3_errmsg\nskip sqlite3_mprintf # trailing\nname sqlite3_open.filename path\n", diagnostics);
        Assert.False(diagnostics.HasError);
        Assert.Equal(["sqlite3_", "SQLITE_"], options.Prefixes.Order(StringComparer.Ordinal).Reverse().Order(StringComparer.Ordinal).Reverse());
        Assert.Equal(CaseStyle.Keep, options.StyleOf(NameKind.Parameters));
        Assert.Equal(CaseStyle.Camel, options.StyleOf(NameKind.Functions));
        Assert.Equal("Create", options.Names["sqlite3_open"]);
        Assert.Equal("path", options.Names["sqlite3_open.filename"]);
        Assert.Contains("sqlite3_errmsg", options.Free);
        Assert.Contains("sqlite3_mprintf", options.Skip);
    }

    [Fact]
    public void ParsesTheTypeOptionWithItsLine()
    {
        var diagnostics = new DiagnosticBag();
        CImportResult import = Fixtures.Forms.Import();
        ProjectionOptions options = ProjectionOptionsParser.Parse("forms.projection", "# c\ntype buffer Mine.Buffer\n", import.Module, [], [], diagnostics);
        Assert.False(diagnostics.HasError);
        Assert.Equal(new ProjectedType("Mine.Buffer", "forms.projection", 2), options.Types["buffer"]);
    }

    [Fact]
    public void UsesTheDefaultPrefixesWhenNoneIsGiven()
    {
        var diagnostics = new DiagnosticBag();
        ProjectionOptions options = Parse("skip sqlite3_open\n", diagnostics, ["sqlite3_"]);
        Assert.Equal(["sqlite3_"], options.Prefixes);
        Assert.Equal(CaseStyle.Pascal, options.StyleOf(NameKind.Types));
        Assert.Equal(CaseStyle.Camel, options.StyleOf(NameKind.Parameters));
    }

    [Theory]
    [InlineData("rename sqlite3_open X", 1)]
    [InlineData("prefix", 1)]
    [InlineData("case parameters shout", 1)]
    [InlineData("case nothing pascal", 1)]
    [InlineData("name sqlite3_open", 1)]
    [InlineData("skip missing_function", 1)]
    [InlineData("free sqlite3_open.nothing", 1)]
    [InlineData("skip sqlite3_open extra", 1)]
    [InlineData("type sqlite3_open Mine.Open", 1)]
    [InlineData("type sqlite3_missing Mine.Open", 1)]
    [InlineData("type sqlite3_file", 1)]
    public void ReportsABadLineAsCd6018(string line, int expected)
    {
        var diagnostics = new DiagnosticBag();
        Parse("prefix sqlite3_\n" + line + "\n", diagnostics);
        Assert.Equal(expected, diagnostics.Items.Count(d => d.Code == DiagnosticCode.CD6018));
        Assert.Equal(2, diagnostics.Items.Single().Location.Line);
    }
}
