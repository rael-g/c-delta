using CDelta.Ir;

namespace CDelta.Projection.CSharp;

internal partial class ProjectionEmitter
{
    protected const string OwnLocal = "cdOwn";
    protected const string NoCell = "no callback cell";

    protected readonly record struct SlotField(StructFieldShape Field, SlotShape Slot, string Member)
    {
        public string Name => Field.Name;

        public TypeId Type => Field.Type;
    }

    protected sealed record CallbackField(SlotField Field, string Delegate, string Trampoline);

    private bool IsCallbackField(StructShape shape, StructFieldShape field) =>
        shape.ContextTable >= 0 && field.Role == StructFieldRole.ContextSlot
        && Analysis.ContextTables[shape.ContextTable].Slots.Exists(slot => slot.Field == field.Name && IsAnswered(slot));

    private bool HasCallbackCell(StructShape shape) => shape.Fields.Exists(field => IsCallbackField(shape, field));

    private List<CallbackField> ElementFields(StructShape shape)
    {
        if (shape.ElementTable < 0)
        {
            return [];
        }

        TableShape table = Analysis.ElementTables[shape.ElementTable];
        return [.. shape.Fields.Where(field => field.Role == StructFieldRole.ElementCallback).Select(field =>
        {
            SlotShape slot = table.Slots.Single(item => item.Field == field.Name);
            return new CallbackField(new SlotField(field, slot, field.Member), shape.Name + field.Member, string.Empty);
        })];
    }

    protected virtual List<(string Key, string Line)> ElementProperties(StructShape shape, List<string> lines)
    {
        var surface = new List<(string Key, string Line)>();
        string member = Indent + Indent;
        foreach (CallbackField item in ElementFields(shape))
        {
            TableShape table = Analysis.ElementTables[shape.ElementTable];
            string storage = PrivatePrefix + item.Field.Name;
            EmitElementDelegate(table, item);
            lines.Add(string.Empty);
            lines.AddRange(
            [
                member + "[Stored(CapturesNothing = true)]",
                member + "public " + item.Delegate + " " + item.Field.Member,
                member + "{",
                member + Indent + "set => " + storage + " = (" + Raw(item.Field.Type) + ")CallbackCells.Function(value);",
                member + "}",
            ]);
            surface.Add((shape.Key + "." + item.Field.Name, item.Field.Member + " -> " + item.Delegate));
        }

        return surface;
    }

    private void EmitElementDelegate(TableShape table, CallbackField item)
    {
        string trampolineName = item.Delegate + TrampolineSuffix;
        _signatureOnly = Keeps(item.Field.Slot.Shape);
        ProjectionMember forward = Build(item.Field.Slot.Shape, item.Field.Slot.Method, EnumerateMode.None, new SlotCall(_ => string.Empty, _ => string.Empty));
        _signatureOnly = false;
        var block = new ProjectionTypeBlock("delegate", item.Delegate);
        block.Source.Add(Indent + "[CCallback(typeof(" + ApiName + "), \"" + trampolineName + "\")]");
        block.Source.Add(Indent + Access + " unsafe delegate " + forward.Return + " " + item.Delegate + "(" + forward.Parameters + ");");
        block.SurfaceLines.Add("Invoke(" + SurfaceParameters(forward.Parameters) + ") -> " + forward.Return);
        _blocks.Add(block);
        List<string> trampoline = SlotFunction(table, item.Field.Slot, forward, trampolineName, _ => string.Empty, CallbackLocal);
        string opening = trampolineName + "(";
        trampoline[0] = trampoline[0].Replace(opening, opening + item.Delegate + " " + CallbackLocal + ", ", StringComparison.Ordinal);
        _apiMembers.Add((table.Key, string.Join("\n", trampoline), string.Empty));
    }

    protected List<CallbackField> CallbackFields(StructShape shape, TableShape table) =>
        [.. shape.Fields.Where(field => IsCallbackField(shape, field)).Select(field =>
        {
            SlotShape slot = table.Slots.Single(item => item.Field == field.Name);
            return new CallbackField(new SlotField(field, slot, field.Member), shape.Name + field.Member, "(" + Raw(field.Type) + ")&" + ApiName + "." + shape.Name + field.Member + TrampolineSuffix);
        })];

    protected static string OwnFields(List<CallbackField> fields) =>
        string.Join(" && ", fields.Select(item => "(" + PrivatePrefix + item.Field.Name + " == null || " + PrivatePrefix + item.Field.Name + " == " + item.Trampoline + ")"));

    protected virtual List<(string Key, string Line)> CallbackProperties(StructShape shape, List<string> lines)
    {
        TableShape table = Analysis.ContextTables[shape.ContextTable];
        string context = PrivatePrefix + shape.Fields.Single(field => field.Role == StructFieldRole.ContextPointer).Name;
        string cell = shape.Name + CellSuffix;
        string member = Indent + Indent;
        string body = member + Indent;
        List<CallbackField> fields = CallbackFields(shape, table);
        ProjectionTypeBlock held = Hidden("struct", cell);
        held.Source.Add(Indent + Access + " unsafe struct " + cell);
        held.Source.Add(Indent + "{");
        held.Source.Add(member + "public CallbackHeader " + CellHeader + ";");
        held.Source.AddRange(fields.Select(item => member + "public " + item.Delegate + " " + item.Field.Member + ";"));
        held.Source.Add(Indent + "}");
        string own = OwnFields(fields);
        var surface = new List<(string Key, string Line)>();
        foreach (CallbackField item in fields)
        {
            string storage = PrivatePrefix + item.Field.Name;
            string read = "Unsafe.AsRef<" + cell + ">(" + context + ")." + item.Field.Member;
            ProjectionMember forward = EmitFieldDelegate(table, item, cell);
            lines.Add(string.Empty);
            if (table.KeptPastCall)
            {
                lines.Add(member + "[Stored]");
            }

            lines.AddRange(
            [
                member + "public " + item.Delegate + " " + item.Field.Member,
                member + "{",
                body + "get",
                body + "{",
                body + Indent + "if (" + storage + " == " + item.Trampoline + ")",
                body + Indent + "{",
                body + Indent + Indent + "return " + read + ";",
                body + Indent + "}",
                string.Empty,
                body + Indent + "return " + (Keeps(item.Field.Slot.Shape) ? "null" : ApiName + "." + item.Delegate + OverSuffix + "(" + storage + ", " + context + ")") + ";",
                body + "}",
                string.Empty,
                body + "set",
                body + "{",
                body + Indent + "bool " + OwnLocal + " = " + own + ";",
                body + Indent + "if (!" + OwnLocal + " || !CallbackCells.Holds(" + context + "))",
                body + Indent + "{",
                body + Indent + Indent + "throw Intrinsics.Panic(\"" + NoCell + "\"u8);",
                body + Indent + "}",
                string.Empty,
                body + Indent + read + " = value;",
                body + Indent + storage + " = value == null ? null : " + item.Trampoline + ";",
                body + "}",
                member + "}",
            ]);
            surface.Add((shape.Key + "." + item.Field.Name, item.Field.Member + " -> " + item.Delegate));
        }

        lines.Add(string.Empty);
        lines.AddRange(
        [
            member + "public " + shape.Name + "(IAllocator allocator)",
            member + "{",
            body + "this = default;",
            body + "ref " + cell + " " + CellReference + " = ref CallbackCells.AllocateHeld<" + cell + ">(allocator);",
            body + context + " = Unsafe.AsPointer(ref " + CellReference + ");",
            member + "}",
            string.Empty,
            member + "public void Dispose()",
            member + "{",
            body + "bool " + OwnLocal + " = " + own + ";",
            body + "if (" + OwnLocal + ")",
            body + "{",
            body + Indent + "CallbackCells.FreeHeld(" + context + ");",
            body + "}",
            string.Empty,
            body + context + " = null;",
            .. fields.Select(item => body + PrivatePrefix + item.Field.Name + " = null;"),
            member + "}",
        ]);
        surface.Add((shape.Key, shape.Name + "(IAllocator allocator)"));
        surface.Add((shape.Key, "Dispose() -> void"));
        return surface;
    }

    private ProjectionMember EmitFieldDelegate(TableShape table, CallbackField item, string cell)
    {
        var call = new SlotCall(
            args => "((" + Raw(item.Field.Type) + ")CallbackCells.First(" + PairLocal + "))(" + string.Join(", ", args) + ")",
            parameter => "(" + Raw(parameter.Type) + ")CallbackCells.Second(" + PairLocal + ")");
        bool keeps = Keeps(item.Field.Slot.Shape);
        _signatureOnly = keeps;
        ProjectionMember forward = Build(item.Field.Slot.Shape, item.Field.Slot.Method, EnumerateMode.None, call);
        _signatureOnly = false;
        var block = new ProjectionTypeBlock("delegate", item.Delegate);
        block.Source.Add(Indent + CallbackAttribute);
        block.Source.Add(Indent + Access + " unsafe delegate " + forward.Return + " " + item.Delegate + "(" + forward.Parameters + ");");
        block.SurfaceLines.Add("Invoke(" + SurfaceParameters(forward.Parameters) + ") -> " + forward.Return);
        _blocks.Add(block);
        List<string> trampoline = SlotFunction(
            table,
            item.Field.Slot,
            forward,
            item.Delegate + TrampolineSuffix,
            context => item.Delegate + " " + CallbackLocal + " = Unsafe.AsRef<" + cell + ">(" + context + ")." + item.Field.Member + ";",
            CallbackLocal);
        _apiMembers.Add((table.Key, string.Join("\n", trampoline), string.Empty));
        if (keeps)
        {
            return forward;
        }

        string member = Indent + Indent;
        string body = member + Indent;
        List<string> lines =
        [
            member + "internal static " + item.Delegate + " " + item.Delegate + OverSuffix + "(" + Raw(item.Field.Type) + " function, void* context)",
            member + "{",
            body + "if (function == null)",
            body + "{",
            body + Indent + "return null;",
            body + "}",
            string.Empty,
            body + "Handle<CallbackHeader> " + PairLocal + " = CallbackCells.Pair((void*)function, context);",
            body + "return (" + SurfaceParameters(forward.Parameters) + ") =>",
            body + "{",
        ];
        lines.AddRange(forward.Body.Select(line => line.Length == 0 ? line : body + Indent + line));
        lines.Add(body + "};");
        lines.Add(member + "}");
        _apiMembers.Add((table.Key, string.Join("\n", lines), string.Empty));
        return forward;
    }
}
