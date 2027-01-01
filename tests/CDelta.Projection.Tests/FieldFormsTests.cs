using CDelta.Tests;

namespace CDelta.Projection.Tests;

public sealed class FieldFormsTests
{
    private static readonly Fixture _fields = new(
        "fields",
        "Fields",
        ["fields.h"],
        [],
        """
        fl_grid.keys ann.borrowed(scope: static)
        fl_links.maybe ann.optional
        fl_links.payload ann.typed
        fl_links.window ann.borrowed(scope: static)
        fl_links.cols ann.sequence(count: col_count) ann.borrowed(scope: static)
        fl_links.files ann.text(depth: 1) ann.sequence(count: file_count)
        fl_cmd_new ann.owned(release: fl_cmd_free)
        fl_cmd_main ann.borrowed(scope: static)
        fl_cmd_sum.cmds ann.sequence(count: count)
        fl_cmd_take.cmds ann.sequence(count: count) ann.owned(release: fl_cmd_free)
        fl_pix_new ann.owned(release: fl_pix_free)
        fl_frame.pix ann.borrowed(scope: static)
        fl_rename.name ann.inout ann.text
        fl_page_handle ann.owner(value: ref, release: destroy)
        fl_page_make.out ann.out
        fl_pen ann.table(self: self)
        fl_pen_handle ann.owner(value: ref, release: destroy)
        fl_pen_make.out ann.out
        fl_sketch.pen ann.borrowed(scope: call)
        fl_print.pages ann.sequence(count: count) ann.borrowed(scope: call)
        fl_board ann.table(self: self)
        fl_job.user ann.context(callback: run, index: 1, scope: owner)
        fl_job.run.0 ann.borrowed(scope: call)
        """,
        "prefix fl_ FL_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    [Fact]
    public void AFixedArrayOfProjectedTypesIsAFieldOfThoseTypes()
    {
        ProjectionAnalysis analysis = Analyze();
        List<StructFieldShape> grid = Struct(analysis, "fl_grid").Fields;
        Assert.Equal([StructFieldRole.Array, StructFieldRole.Array, StructFieldRole.Array], grid.Select(field => field.Role));
        Assert.Equal(analysis.OwnerOf("fl_key"), grid[2].Owner);
        Assert.Contains("fl_mood", analysis.Enums);
        Assert.Equal(StructFieldRole.Array, Struct(analysis, "fl_wrapped").Fields[0].Role);
    }

    [Fact]
    public void AFixedArrayOfUnprojectedPointersOrStructsRefusesItsStruct()
    {
        ProjectionAnalysis analysis = Analyze();
        Assert.Contains(new Refusal("fl_raw", "raw pointer"), analysis.Refusals);
        Assert.Contains(new Refusal("fl_holds_bits", "layout"), analysis.Refusals);
    }

    [Fact]
    public void APointerFieldHasTheFormOfWhatItPointsTo()
    {
        ProjectionAnalysis analysis = Analyze();
        List<StructFieldShape> links = Struct(analysis, "fl_links").Fields;
        Assert.Equal(
            [StructFieldRole.StructPointer, StructFieldRole.StructPointer, StructFieldRole.TypedPointer, StructFieldRole.Address, StructFieldRole.Sequence, StructFieldRole.Count, StructFieldRole.TextSequence, StructFieldRole.Count, StructFieldRole.Owner],
            links.Select(field => field.Role));
        Assert.Equal((false, true), (links[0].Optional, links[0].ConstPointee));
        Assert.Equal((true, false), (links[1].Optional, links[1].ConstPointee));
        Assert.Contains(new Refusal("fl_untyped", "raw pointer"), analysis.Refusals);
        Assert.Equal(StructFieldRole.StructPointer, Struct(analysis, "fl_endless").Fields[0].Role);
    }

    [Fact]
    public void ALentPointerToAnOwnedTypeIsAHandleNamedApartFromItsOwner()
    {
        ProjectionAnalysis analysis = Analyze();
        FunctionShape main = Shape(analysis, "fl_cmd_main");
        Assert.Equal(ReturnRole.Owned, main.Return);
        Assert.Equal("CmdHandle", analysis.OwnerName(main.ReturnOwner));
        Assert.True(analysis.Owners[main.ReturnOwner].IsHandle);
        Assert.Equal("Cmd", analysis.OwnerName(Shape(analysis, "fl_cmd_one").Params[0].Owner));
        Assert.Equal("PixHandle", analysis.OwnerName(Struct(analysis, "fl_frame").Fields[0].Owner));
        Assert.Equal(ParamRole.Sequence, Shape(analysis, "fl_cmd_sum").Params[0].Role);
        Assert.Contains(new Refusal("fl_cmd_take", "raw pointer"), analysis.Refusals);
        Assert.Equal(ParamRole.TextInOut, Shape(analysis, "fl_rename").Params[0].Role);
    }

    [Fact]
    public void AHandleHandedInAStructThatOnlyASlotTakesIsAHandle()
    {
        ProjectionAnalysis analysis = Analyze();
        Assert.True(analysis.Owners[analysis.OwnerOf("fl_ctx")].IsHandle);
        Assert.True(analysis.StructOf("fl_job") >= 0, string.Join(", ", analysis.Refusals));
    }

    [Fact]
    public void AStructThatOnlyAnOwnerStructEndsIsAHandleWhereItIsLent()
    {
        ProjectionAnalysis analysis = Analyze();
        OwnerInfo page = analysis.Owners[analysis.OwnerOf("fl_page")];
        Assert.True(page.IsHandle);
        Assert.Equal("Page", analysis.OwnerName(analysis.OwnerOf("fl_page")));
        Assert.Equal(ParamRole.Sequence, Shape(analysis, "fl_print").Params[0].Role);
        Assert.True(Shape(analysis, "fl_turn").IsProjected, string.Join(", ", analysis.Refusals));
    }

    [Fact]
    public void ATableThatAnOwnerStructEndsStaysATableWhereItIsLent()
    {
        ProjectionAnalysis analysis = Analyze();
        Assert.True(analysis.TableOf("fl_pen") >= 0);
        Assert.Equal(-1, analysis.OwnerOf("fl_pen"));
        Assert.True(Shape(analysis, "fl_sketch").IsProjected, string.Join(", ", analysis.Refusals));
    }

    private static FunctionShape Shape(ProjectionAnalysis analysis, string key) => analysis.Functions.Single(shape => shape.Key == key);

    private static StructShape Struct(ProjectionAnalysis analysis, string key) => analysis.Structs[analysis.StructOf(key)];

    private static ProjectionAnalysis Analyze() => _fields.Analyze(_fields.Import());
}
