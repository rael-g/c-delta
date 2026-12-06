using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Ir;
using CDelta.Tests;

namespace CDelta.Projection.Tests;

public sealed class AnalysisTests
{
    [Fact]
    public void FindsTheOwnersReceiversAndReleasesOfSqlite()
    {
        CImportResult import = Fixtures.Sqlite.Import();
        ProjectionAnalysis analysis = Fixtures.Sqlite.Analyze(import);
        Assert.Equal(["sqlite3", "sqlite3_stmt"], analysis.Owners.Select(o => o.Key));
        Assert.Equal(["sqlite3_close", "sqlite3_finalize"], analysis.Owners.Select(o => o.Release));
        FunctionShape exec = Shape(analysis, "sqlite3_exec");
        Assert.Equal(analysis.OwnerOf("sqlite3"), exec.Receiver);
        FunctionShape version = Shape(analysis, "sqlite3_libversion");
        Assert.Equal(FunctionShape.None, version.Receiver);
        Assert.True(Shape(analysis, "sqlite3_close").Release);
        Assert.Equal("Database", analysis.TypeName("sqlite3"));
        Assert.Equal("Statement", analysis.TypeName("sqlite3_stmt"));
    }

    [Fact]
    public void ReadsTheStatusTypesAndTheirSuccesses()
    {
        ProjectionAnalysis analysis = Fixtures.Sqlite.Analyze(Fixtures.Sqlite.Import());
        StatusType status = Assert.Single(analysis.StatusTypes);
        Assert.Equal("SqliteStatus", status.Name);
        Assert.Equal("SqliteStatusError", status.ErrorName);
        Assert.True(status.HasMask);
        string[] names = [.. status.Members.Select(m => m.Name)];
        Assert.Contains("Ok", names);
        Assert.Contains("Busy", names);
        Assert.Contains("BusyRecovery", names);
        Assert.Equal(["Ok", "Row", "Done", "OkLoadPermanently", "OkSymlink"], status.Members.Where(m => m.Success).Select(m => m.Name));
        Assert.Equal([100, 101], Shape(analysis, "sqlite3_step").Successes.Select(v => (int)v));
        Assert.Equal([0], Shape(analysis, "sqlite3_close").Successes.Select(v => (int)v));
    }

    [Fact]
    public void RefusesWhatItCannotProjectWithAReason()
    {
        ProjectionAnalysis analysis = Fixtures.Sqlite.Analyze(Fixtures.Sqlite.Import());
        Assert.Contains(new Refusal("sqlite3_mprintf", ProjectionAnalyzer.ReasonVariadic), analysis.Refusals);
        Assert.Contains(new Refusal("sqlite3_exec", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Contains(new Refusal("sqlite3_prepare_v2", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.DoesNotContain(analysis.Refusals, r => r.Key == "sqlite3_close");
    }

    [Fact]
    public void RefusesEveryDeclarationThatNamesASkippedType()
    {
        Fixture fixture = Fixtures.Sqlite with { Options = Fixtures.Sqlite.Options + "\nskip sqlite3_stmt\n" };
        ProjectionAnalysis analysis = fixture.Analyze(fixture.Import());
        Assert.Contains(new Refusal("sqlite3_stmt", "skip"), analysis.Refusals);
        Assert.Contains(new Refusal("sqlite3_step", "skip"), analysis.Refusals);
        Assert.Contains(new Refusal("sqlite3_column_int", "skip"), analysis.Refusals);
        Assert.DoesNotContain(analysis.Refusals, r => r.Key == "sqlite3_close");
        Assert.Equal("skip", ProjectionAnalyzer.ReasonSkip);
        Assert.Equal("variadic", ProjectionAnalyzer.ReasonVariadic);
    }

    [Fact]
    public void ReadsATaggedStructPassedByConstPointer()
    {
        ProjectionAnalysis analysis = Fixtures.Forms.Analyze(Fixtures.Forms.Import());
        FunctionShape configure = Shape(analysis, "configure");
        Assert.True(configure.IsProjected);
        Assert.Equal(ParamRole.Tagged, configure.Params[0].Role);
        Assert.Equal("kind", configure.Params[0].TagField);
        Assert.Equal(7, (int)configure.Params[0].TagValue);
        Assert.Contains(new Refusal("reconfigure", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Contains(analysis.Owners, o => o.Key == "buffer" && o.ValueOwner);
    }

    [Fact]
    public void ReadsTheCallbacksAndTheirContexts()
    {
        ProjectionAnalysis analysis = Fixtures.Forms.Analyze(Fixtures.Forms.Import());
        FunctionShape visit = Shape(analysis, "visit_all");
        Assert.True(visit.IsProjected);
        Assert.Equal(ParamRole.Callback, visit.Params[2].Role);
        Assert.Equal(ParamRole.Context, visit.Params[3].Role);
        Assert.Equal(2, visit.Params[3].Callback);
        Assert.Equal(3, visit.Params[2].Context);
        Assert.Equal("nonzero", visit.Params[2].Stop);
        Assert.Equal("visit_fn", visit.Params[2].Typedef);
        FunctionShape each = Shape(analysis, "each_value");
        Assert.Equal(string.Empty, each.Params[2].Stop);
        Assert.Equal(string.Empty, each.Params[2].Typedef);
        Assert.Contains(new Refusal("visit_text", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Contains(new Refusal("scan_later", ProjectionAnalyzer.ReasonContext), analysis.Refusals);
    }

    [Fact]
    public void ReadsTheStatusOfAnEnumAndTheEnumerationsOfVulkan()
    {
        ProjectionAnalysis analysis = Fixtures.Vulkan.Analyze(Fixtures.Vulkan.Import());
        StatusType status = Assert.Single(analysis.StatusTypes);
        Assert.True(status.FromEnum);
        Assert.Equal("ResultCode", status.Name);
        FunctionShape extensions = Shape(analysis, "vkEnumerateInstanceExtensionProperties");
        Assert.True(extensions.EnumerateCount >= 0);
        Assert.Equal(ReturnRole.Status, extensions.Return);
        Assert.Contains(new Refusal("vkEnumeratePhysicalDevices", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Contains(new Refusal("vkCreateInstance", ProjectionAnalyzer.ReasonRawPointer), analysis.Refusals);
        Assert.Contains("VkQueueFlagBits", analysis.Enums);
    }

    [Fact]
    public void ReadsTheOwnerWithAStatusRelease()
    {
        ProjectionAnalysis analysis = Fixtures.Zlib.Analyze(Fixtures.Zlib.Import());
        OwnerInfo owner = Assert.Single(analysis.Owners);
        Assert.Equal("gzFile_s", owner.Key);
        Assert.Equal("gzclose", owner.Release);
        Assert.Equal("GzFile", analysis.TypeName("gzFile_s"));
        Assert.Equal(ParamRole.Sequence, Shape(analysis, "gzread").Params[1].Role);
        Assert.Equal(ParamRole.Count, Shape(analysis, "gzread").Params[2].Role);
        Assert.Equal(ParamRole.InOut, Shape(analysis, "compress").Params[1].Role == ParamRole.Count ? ParamRole.InOut : ParamRole.Plain);
    }

    private static FunctionShape Shape(ProjectionAnalysis analysis, string key) => analysis.Functions.Single(f => f.Key == key);
}
