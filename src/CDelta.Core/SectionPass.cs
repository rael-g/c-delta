using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core;

public static class SectionPass
{
    private const string MachOMarker = "apple";
    private const char SegmentSeparator = ',';

    public static void Run(Module module, string triple, DiagnosticBag diagnostics)
    {
        if (!triple.Contains(MachOMarker, StringComparison.Ordinal))
        {
            return;
        }

        foreach (FunctionDecl function in module.Functions)
        {
            if (!function.Section.IsNone)
            {
                Check(module, module.Text(function.Section), function.Span, module.Text(function.Name), diagnostics);
            }
        }

        foreach (GlobalDecl global in module.Globals)
        {
            if (!global.Section.IsNone)
            {
                Check(module, module.Text(global.Section), global.Span, module.Text(global.Name), diagnostics);
            }
        }
    }

    private static void Check(Module module, string section, SourceSpan span, string name, DiagnosticBag diagnostics)
    {
        if (section.Contains(SegmentSeparator, StringComparison.Ordinal))
        {
            return;
        }

        string path = span.IsNone ? module.Name : module.Sources[span.File.Index].FullPath;
        diagnostics.Add(
            DiagnosticCode.CD6016,
            new Location(path, span.Line, span.Column),
            new Note(null, "the section of " + name + " needs the form segment,section on Mach-O"));
    }
}
