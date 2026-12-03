using CDelta.Diagnostics;

namespace CDelta.Ir;

public static class IrVerifier
{
    public static DiagnosticBag Verify(Module module, ModuleStage stage)
    {
        var bag = new DiagnosticBag();
        if (module.Stage != stage)
        {
            Report(bag, module, SourceSpan.None, module.Name, "module stage is " + IrNames.Stage(module.Stage) + ", expected " + IrNames.Stage(stage));
        }

        for (int i = 0; i < module.Structs.Count; i++)
        {
            StructDecl declaration = module.Structs[i];
            if (stage == ModuleStage.Final && declaration.Size == StructDecl.NotComputed)
            {
                Report(bag, module, declaration.Span, module.Text(declaration.Key), "a struct has no layout in the final stage");
            }
        }

        for (int i = 0; i < module.Globals.Count; i++)
        {
            GlobalDecl global = module.Globals[i];
            string name = module.Text(global.Key);
            if (global.Type.Index < 0 || global.Type.Index >= module.Types.Count)
            {
                Report(bag, module, global.Span, name, "the global type does not resolve");
            }
            else if (global.TypeParams.Count > 0 && stage != ModuleStage.Lowered)
            {
                Report(bag, module, global.Span, name, "a generic global is allowed in the lowered stage only");
            }
            else if (global.ComptimeInitializer is { } initializer)
            {
                if (stage != ModuleStage.Lowered)
                {
                    Report(bag, module, global.Span, name, "a comptime initializer is allowed in the lowered stage only");
                }
                else if (module.Functions[initializer.Index] is var function && (function.Params.Count != 0 || function.Return != global.Type))
                {
                    Report(bag, module, global.Span, name, "the comptime initializer takes no parameters and returns the type of the global");
                }
            }
            else if (global.Linkage != LinkageKind.Extern && global.Initializer.IsNone && stage != ModuleStage.Lowered)
            {
                Report(bag, module, global.Span, name, "a global has no initializer");
            }
            else if (!global.Initializer.IsNone && module.Constants[global.Initializer.Index].Type != global.Type)
            {
                Report(bag, module, global.Span, name, "the initializer has another type than the global");
            }
        }

        for (int i = 0; i < module.Functions.Count && stage != ModuleStage.Lowered; i++)
        {
            FunctionDecl function = module.Functions[i];
            for (int j = 0; j < function.Params.Count; j++)
            {
                if (module.Params[function.Params.Start + j].Comptime)
                {
                    Report(bag, module, function.Span, module.Text(function.Key), "a comptime parameter is allowed in the lowered stage only");
                }
            }
        }

        for (int i = 0; i < module.Functions.Count; i++)
        {
            new FunctionVerifier(module, stage, new FunctionId(i), bag).Run();
        }

        return bag;
    }

    internal static void Report(DiagnosticBag bag, Module module, SourceSpan span, string function, string detail)
    {
        Location location = span.IsNone || span.File.Index >= module.Sources.Count
            ? new Location(module.Name, 0, 0)
            : new Location(module.Sources[span.File.Index].FullPath, span.Line, span.Column);
        bag.Add(DiagnosticCode.CD9002, location, new Note(null, function + ": " + detail));
    }
}
