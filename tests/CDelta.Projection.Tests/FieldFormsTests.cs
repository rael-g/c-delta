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

    private static StructShape Struct(ProjectionAnalysis analysis, string key) => analysis.Structs[analysis.StructOf(key)];

    private static ProjectionAnalysis Analyze() => _fields.Analyze(_fields.Import());
}
