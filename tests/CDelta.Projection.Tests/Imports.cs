using CDelta.Diagnostics;
using CDelta.Frontend.C;
using CDelta.Ir;
using CDelta.Toolchain;

namespace CDelta.Projection.Tests;

internal static class Imports
{
    public const string Target = "x86_64-linux-gnu";

    public static CImportResult Read(string[] headers, string[] only, string manifest, string[]? includeDirs = null)
    {
        var diagnostics = new DiagnosticBag();
        IReadOnlyList<string> system = new ClangProvider(new ProcessRunner(), "clang").SystemIncludeDirectories(Target);
        var options = new ReadOptions(Target, system, includeDirs ?? [], [], [new AnnotationManifest("test.ann", manifest, true)]);
        CImportResult result = CHeaderReader.Read("probe", [new ImportRequest(headers, [], [], only)], options, diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + i.Location.Path + ":" + i.Location.Line + " " + string.Join(",", i.Notes.Select(n => n.Text)))));
        return result;
    }

    public static List<ProjectionConstant> Constants(CImportResult result) =>
        [.. result.Macros.Where(m => m.Kind == MacroKind.Integer).Select(m => new ProjectionConstant(m.Name, m.Integer, m.CType))];

    public static void Status(Module module, string function, string prefix, int? mask = null, params Int128[] successes)
    {
        var builder = new ModuleBuilder(module);
        var arguments = new List<(string? Name, ConstId Value)> { ("type", builder.TextConstant(prefix)) };
        if (successes.Length == 0)
        {
            arguments.Add(("success", builder.TextConstant("zero")));
        }

        foreach (Int128 success in successes)
        {
            arguments.Add(("success", builder.IntConstant(builder.Primitive(TypeKind.I64), success)));
        }

        if (mask is { } bits)
        {
            arguments.Add(("mask", builder.IntConstant(builder.Primitive(TypeKind.I64), bits)));
        }

        FunctionId id = module.FunctionsByKey[function];
        module.Functions[id.Index] = module.Functions[id.Index] with { Attributes = builder.AppendAttribute(module.Functions[id.Index].Attributes, "ann.status", arguments) };
    }
}
