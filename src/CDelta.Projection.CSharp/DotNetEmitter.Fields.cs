using CDelta.Ir;
namespace CDelta.Projection.CSharp;

internal sealed partial class DotNetEmitter
{
    private const string CellsName = "CdCells";

    private const string CellsSource = """
        internal static class CdCells
        {
            private static readonly System.Collections.Generic.HashSet<nint> s_held = new();

            internal static nint Hold(object value)
            {
                nint handle = GCHandle.ToIntPtr(GCHandle.Alloc(value));
                lock (s_held)
                {
                    s_held.Add(handle);
                }

                return handle;
            }

            internal static bool Holds(nint handle)
            {
                lock (s_held)
                {
                    return s_held.Contains(handle);
                }
            }

            internal static void Free(nint handle)
            {
                lock (s_held)
                {
                    if (!s_held.Remove(handle))
                    {
                        return;
                    }
                }

                GCHandle.FromIntPtr(handle).Free();
            }
        }
        """;

    private const string CellClassSuffix = "Cell";

    protected override List<(string Key, string Line)> ElementProperties(StructShape shape, List<string> lines)
    {
        var surface = new List<(string Key, string Line)>();
        if (shape.ElementTable < 0)
        {
            return surface;
        }

        TableShape table = Analysis.ElementTables[shape.ElementTable];
        foreach (StructFieldShape field in shape.Fields.Where(item => item.Role == StructFieldRole.ElementCallback))
        {
            string type = ContextAsInteger(field.Type, table.Slots.Single(slot => slot.Field == field.Name).ObjectIndex);
            lines.Add(string.Empty);
            lines.Add(Indent + Indent + "public " + type + " " + field.Member + ";");
            surface.Add((shape.Key + "." + field.Name, field.Member + " -> " + type));
        }

        return surface;
    }

    private string ContextAsInteger(TypeId function, int context)
    {
        SigNode sig = _module.Sigs[_module.Types[function.Index].A];
        List<string> parts = [.. _module.TypeLists[sig.Params.Index].Select((encoded, i) => i == context ? "nint" : Raw(SigParam.Decode(encoded).Type))];
        parts.Add(Raw(sig.Return));
        return "delegate* unmanaged[Cdecl]<" + string.Join(", ", parts) + ">";
    }

    protected override List<(string Key, string Line)> CallbackProperties(StructShape shape, List<string> lines)
    {
        TableShape table = Analysis.ContextTables[shape.ContextTable];
        string context = PrivatePrefix + shape.Fields.Single(field => field.Role == StructFieldRole.ContextPointer).Name;
        string cell = shape.Name + CellClassSuffix;
        string member = Indent + Indent;
        string body = member + Indent;
        List<CallbackField> fields = CallbackFields(shape, table);
        Helper(CellsName, CellsSource);
        ProjectionTypeBlock held = new("class", cell) { Surfaced = false };
        held.Source.Add(Indent + "internal sealed class " + cell);
        held.Source.Add(Indent + "{");
        held.Source.AddRange(fields.Select(item => member + "public " + item.Delegate + "? " + item.Field.Member + ";"));
        held.Source.Add(Indent + "}");
        _blocks.Add(held);
        string own = OwnFields(fields);
        string handle = "GCHandle.FromIntPtr((nint)" + context + ")";
        var surface = new List<(string Key, string Line)>();
        foreach (CallbackField item in fields)
        {
            string storage = PrivatePrefix + item.Field.Name;
            EmitFieldDelegate(table, item, cell);
            lines.Add(string.Empty);
            lines.AddRange(
            [
                member + "public " + item.Delegate + "? " + item.Field.Member,
                member + "{",
                body + "readonly get",
                body + "{",
                body + Indent + "if (" + storage + " == " + item.Trampoline + ")",
                body + Indent + "{",
                body + Indent + Indent + "return ((" + cell + ")" + handle + ".Target!)." + item.Field.Member + ";",
                body + Indent + "}",
                string.Empty,
                body + Indent + "return " + ApiName + "." + item.Delegate + OverSuffix + "(" + storage + ", " + context + ");",
                body + "}",
                string.Empty,
                body + "set",
                body + "{",
                body + Indent + "bool " + OwnLocal + " = " + own + ";",
                body + Indent + "if (!" + OwnLocal + " || (" + context + " != null && !" + CellsName + ".Holds((nint)" + context + ")))",
                body + Indent + "{",
                body + Indent + Indent + "throw new InvalidOperationException(\"" + NoCell + "\");",
                body + Indent + "}",
                string.Empty,
                body + Indent + "if (" + context + " == null)",
                body + Indent + "{",
                body + Indent + Indent + context + " = (void*)" + CellsName + ".Hold(new " + cell + "());",
                body + Indent + "}",
                string.Empty,
                body + Indent + "((" + cell + ")" + handle + ".Target!)." + item.Field.Member + " = value;",
                body + Indent + storage + " = value == null ? null : " + item.Trampoline + ";",
                body + "}",
                member + "}",
            ]);
            surface.Add((shape.Key + "." + item.Field.Name, item.Field.Member + " -> " + item.Delegate));
        }

        lines.Add(string.Empty);
        lines.AddRange(
        [
            member + "public void Dispose()",
            member + "{",
            body + "bool " + OwnLocal + " = " + own + ";",
            body + "if (" + OwnLocal + " && " + context + " != null)",
            body + "{",
            body + Indent + CellsName + ".Free((nint)" + context + ");",
            body + "}",
            string.Empty,
            body + context + " = null;",
            .. fields.Select(item => body + PrivatePrefix + item.Field.Name + " = null;"),
            member + "}",
        ]);
        surface.Add((shape.Key, "Dispose() -> void"));
        return surface;
    }

    private void EmitFieldDelegate(TableShape table, CallbackField item, string cell)
    {
        string pointer = Raw(item.Field.Field.Type);
        var call = new SlotCall(
            args => "((" + pointer + ")function)(" + string.Join(", ", args) + ")",
            parameter => "(" + Raw(parameter.Type) + ")context");
        ProjectionMember forward = Build(item.Field.Slot.Shape, item.Field.Slot.Method, EnumerateMode.None, call);
        var block = new ProjectionTypeBlock("delegate", item.Delegate);
        block.Source.Add(Indent + Access + " unsafe delegate " + forward.Return + " " + item.Delegate + "(" + forward.Parameters + ");");
        block.SurfaceLines.Add("Invoke(" + SurfaceParameters(forward.Parameters) + ") -> " + forward.Return);
        _blocks.Add(block);
        List<string> trampoline = Trampoline(
            table,
            item.Field.Slot,
            forward,
            item.Delegate + TrampolineSuffix,
            userData => item.Delegate + " " + CallbackLocal + " = ((" + cell + ")GCHandle.FromIntPtr((nint)" + userData + ").Target!)." + item.Field.Member + "!;",
            CallbackLocal);
        _apiMembers.Add((table.Key, string.Join("\n", trampoline), string.Empty));
        string member = Indent + Indent;
        string body = member + Indent;
        List<string> lines =
        [
            member + "internal static " + item.Delegate + "? " + item.Delegate + OverSuffix + "(" + pointer + " function, void* context)",
            member + "{",
            body + "if (function == null)",
            body + "{",
            body + Indent + "return null;",
            body + "}",
            string.Empty,
            body + "nint address = (nint)function;",
            body + "nint data = (nint)context;",
            body + "return (" + forward.Parameters + ") =>",
            body + "{",
            body + Indent + pointer + " function = (" + pointer + ")address;",
            body + Indent + "void* context = (void*)data;",
        ];
        lines.AddRange(forward.Body.Select(line => line.Length == 0 ? line : body + Indent + line));
        lines.Add(body + "};");
        lines.Add(member + "}");
        _apiMembers.Add((table.Key, string.Join("\n", lines), string.Empty));
    }
}
