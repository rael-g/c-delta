using System.Globalization;
using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

internal sealed partial class ZigEmitter
{
    private const string TypedName = "T";
    private const string HelperTypeName = "cd_type";
    private const string ScratchName = "scratch";
    private string _typed = TypedName;
    private const string LocalPrefix = "cd_";
    private const string StopWhenZero = "zero";
    private const string ContextName = "context";
    private const string ReturnCountName = LocalPrefix + "count";

    private enum EnumerateMode
    {
        None,
        Count,
        Items,
    }

    private sealed record Member(List<string> Parameters, string Return, List<string> Body);

    private sealed record SlotCall(Func<List<string>, string> Call, string ObjectArgument, bool Tabled = false);

    private sealed class Draft
    {
        public List<(int Order, int Rank, string Text)> Parameters { get; } = [];

        public List<string> Before { get; } = [];

        public List<string> Arguments { get; } = [];

        public List<string> After { get; } = [];

        public List<string> Success { get; } = [];

        public List<string> Failure { get; } = [];

        public string? Produced { get; set; }

        public string? ProducedType { get; set; }

        public string? CountType { get; set; }

        public string? ItemType { get; set; }

        public string? ReturnLength { get; set; }
    }

    private void EmitFunctions()
    {
        foreach (ProjectionConstant constant in _analysis.Constants)
        {
            if (!_analysis.Options.Skip.Contains(constant.Name) && !_refused.Contains(constant.Name))
            {
                string name = ZigNames.Of(_analysis.ConstantName(constant.Name));
                _constants.Add((constant.Name, "pub const " + name + ": " + ZigLiterals.IntegerType(constant.CType, constant.Value) + " = " + Number(constant.Value) + ";"));
            }
        }

        foreach (FunctionShape shape in _analysis.Functions)
        {
            if (!shape.IsProjected || shape.Release || shape.Receiver >= 0 || _refused.Contains(shape.Key))
            {
                continue;
            }

            foreach ((string name, EnumerateMode mode) in ModesOf(shape))
            {
                Member member = Build(shape, mode, [], null, string.Empty);
                List<string> lines = DocLines(shape.Key);
                lines.AddRange(Function("pub fn " + ZigNames.Of(name) + "(" + string.Join(", ", member.Parameters) + ") " + member.Return, member.Body));
                _functions.Add((shape.Key + "/" + name, Block(lines, 0)));
            }
        }

        EmitValueOwners(ValueOwners().Where(owner => !_refused.Contains(owner.Key)).OrderBy(owner => owner.Key, StringComparer.Ordinal).ToList());
    }

    private List<(string Name, EnumerateMode Mode)> ModesOf(FunctionShape shape)
    {
        string name = ZigNames.Bare(_analysis.FunctionName(shape.Key));
        return shape.EnumerateCount >= 0
            ? [(name + "Count", EnumerateMode.Count), (name, EnumerateMode.Items)]
            : [(name, EnumerateMode.None)];
    }

    private string Local(FunctionShape shape, ParamShape item)
    {
        string name = ZigNames.Bare(_analysis.ParameterName(shape.Key, item.Name, item.Index));
        return name.Length == 0 ? "arg" + item.Index.ToString(CultureInfo.InvariantCulture) : name;
    }

    private Member Build(FunctionShape shape, EnumerateMode mode, HashSet<string> container, SlotCall? slot, string receiver)
    {
        var draft = new Draft();
        var scope = new HashSet<string>(container, StringComparer.Ordinal);
        var names = new Dictionary<int, string>();
        foreach (ParamShape item in shape.Params)
        {
            if (item.Role is not (ParamRole.Receiver or ParamRole.Object))
            {
                names[item.Index] = Unique(item.Role == ParamRole.Context ? ContextName : Local(shape, item), scope);
            }
        }

        StatusType? status = shape.Return == ReturnRole.Status ? _analysis.StatusTypes[shape.Status] : null;
        bool oneSuccess = status is not null && shape.Successes.Count == 1 && !shape.StatusNonNegative;
        int folded = oneSuccess && shape.EnumerateCount < 0 && shape.Params.Count(item => item.Role == ParamRole.Out) == 1
            ? shape.Params.First(item => item.Role == ParamRole.Out).Index
            : -1;
        if (shape.IsTyped || shape.IsTypedTable)
        {
            _typed = Unique(TypedName, scope);
            draft.Parameters.Add((-1, 0, "comptime " + _typed + ": type"));
        }

        foreach (ParamShape item in shape.Params)
        {
            Parameter(shape, item, mode, folded, names, scope, draft, slot, receiver);
        }

        var body = new List<string>(draft.Before);
        string call = slot is null
            ? RawPrefix + ZigNames.Of(shape.Key) + "(" + string.Join(", ", draft.Arguments) + ")"
            : slot.Call(draft.Arguments);
        TypeNode returned = Node(shape.RawReturn);
        bool voidReturn = returned.Kind is TypeKind.Void or TypeKind.NoReturn;
        string returnType;
        if (status is { } statusType)
        {
            returnType = StatusBody(shape, statusType, mode, folded, oneSuccess, names, draft, body, call);
        }
        else if (mode != EnumerateMode.None)
        {
            returnType = mode == EnumerateMode.Count ? draft.CountType! : "[]" + draft.ItemType;
            body.Add(voidReturn ? call + ";" : "_ = " + call + ";");
            string count = CountLocal(names[shape.EnumerateCount]);
            body.Add("return " + (mode == EnumerateMode.Count ? count : names[shape.EnumerateItems] + "[0..@intCast(" + count + ")]") + ";");
        }
        else if (draft.Produced is not null)
        {
            returnType = draft.ProducedType!;
            body.Add(voidReturn ? call + ";" : "_ = " + call + ";");
            body.AddRange(draft.After);
            body.AddRange(draft.Success);
            body.Add("return " + draft.Produced + ";");
        }
        else
        {
            if (shape.Return is ReturnRole.Sequence or ReturnRole.View)
            {
                draft.ReturnLength ??= names[shape.ReturnCount];
            }

            returnType = ReturnType(shape, voidReturn);
            bool finishing = draft.After.Count > 0 || draft.Success.Count > 0;
            if (voidReturn)
            {
                body.Add(call + ";");
            }
            else if (finishing)
            {
                body.Add("const " + LocalPrefix + "raw = " + call + ";");
            }

            body.AddRange(draft.After);
            body.AddRange(draft.Success);
            if (!voidReturn)
            {
                body.AddRange(ReturnConversion(shape, finishing ? LocalPrefix + "raw" : call, draft.ReturnLength));
            }
        }

        List<string> parameters = [.. draft.Parameters.OrderBy(item => item.Order).ThenBy(item => item.Rank).Select(item => item.Text)];
        return new Member(parameters, returnType, body);
    }

    private string ChosenType(ParamShape item) => item.Bytes ? "u8" : _typed;

    private string PointerType(ParamShape item) =>
        (item.Optional ? "?" : string.Empty) + (item.StructOut ? StructPointer(PointeeOf(item.Type)) : "*" + ChosenType(item));

    private string StructPointer(TypeId pointer) =>
        (_raw.IsConstPointer(Node(pointer)) ? "*const " : "*") + Projected(PointeeOf(pointer));

    private static string CountLocal(string name) => LocalPrefix + ZigNames.Bare(name) + "_raw";

    private static string SizedLocal(string name) => LocalPrefix + ZigNames.Bare(name) + "_sized";

    private List<string> SizeLines(TypeId structType, string target, int depth)
    {
        var lines = new List<string>();
        StructDecl declaration = _module.Structs[Node(structType).A];
        if (_analysis.SizeFields.TryGetValue(_module.Text(declaration.Key), out int size))
        {
            string sized = ZigNames.Of(_module.Text(_module.Fields[declaration.Fields.Start + size].Name));
            lines.Add(target + "." + sized + " = @sizeOf(" + Raw(structType) + ");");
        }

        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + i];
            if (_analysis.HoldsSize(field.Type))
            {
                lines.AddRange(HeldSizeLines(field.Type, target + "." + ZigNames.Of(_module.Text(field.Name)), depth));
            }
        }

        return lines;
    }

    private List<string> HeldSizeLines(TypeId type, string target, int depth)
    {
        TypeNode node = Node(type);
        if (node.Kind != TypeKind.Array)
        {
            return SizeLines(type, target, depth);
        }

        string item = LocalPrefix + "item" + depth.ToString(CultureInfo.InvariantCulture);
        return
        [
            "for (&" + target + ") |*" + item + "| {",
            .. HeldSizeLines(new TypeId(node.A), item, depth + 1).Select(line => Indent + line),
            "}",
        ];
    }

    private string ViewType(TypeId element) =>
        "[]const *" + (IsReadOnlyView(element) ? "const " : string.Empty) + Projected(PointeeOf(element));

    private bool IsReadOnlyView(TypeId element) => _raw.IsConstPointer(Node(element));

    private string ViewValue(TypeId element, string pointer, string length) =>
        "if (" + pointer + " == null) &.{} else @as([*]const *" + (IsReadOnlyView(element) ? "const " : string.Empty) + Projected(PointeeOf(element))
            + ", @ptrCast(@alignCast(" + pointer + ")))[0..@intCast(" + length + ")]";

    private string ViewCount(FunctionShape shape, ParamShape item, Dictionary<int, string> names)
    {
        ParamShape count = shape.Params[item.Count];
        if (count.Role != ParamRole.ReturnCount)
        {
            return names[count.Index];
        }

        return shape.Return is ReturnRole.Sequence or ReturnRole.View && shape.ReturnCount == count.Index ? ReturnCountName : CountLocal(names[count.Index]);
    }

    private void Parameter(
        FunctionShape shape,
        ParamShape item,
        EnumerateMode mode,
        int folded,
        Dictionary<int, string> names,
        HashSet<string> scope,
        Draft draft,
        SlotCall? slot,
        string receiver)
    {
        string name = names.GetValueOrDefault(item.Index, string.Empty);
        void Visible(string type) => draft.Parameters.Add((item.Index, 1, name + ": " + type));
        switch (item.Role)
        {
            case ParamRole.Receiver:
                draft.Parameters.Add((-1, 1, SelfName + ": " + (item.Consumes ? "*" : string.Empty) + receiver));
                draft.Arguments.Add(SelfName + "." + HandleName);
                if (item.Consumes)
                {
                    draft.After.Add(SelfName + ".* = undefined;");
                }

                break;
            case ParamRole.Count when item.Index == shape.EnumerateCount:
                TypeId counted = PointeeOf(item.Type);
                draft.CountType = Raw(counted);
                string initial = mode == EnumerateMode.Items ? "@intCast(" + names[shape.EnumerateItems] + ".len)" : "0";
                draft.Before.Add("var " + CountLocal(name) + ": " + draft.CountType + " = " + initial + ";");
                draft.Arguments.Add("&" + CountLocal(name));
                break;
            case ParamRole.Sequence when item.Index == shape.EnumerateItems:
                draft.ItemType = Projected(PointeeOf(item.Type));
                if (mode == EnumerateMode.Items)
                {
                    Visible("[]" + draft.ItemType);
                    draft.Arguments.Add("@ptrCast(" + name + ".ptr)");
                }
                else
                {
                    draft.Arguments.Add("null");
                }

                break;
            case ParamRole.Count or ParamRole.Written:
                Counter(shape, item, names, draft);
                break;
            case ParamRole.ReturnCount:
                string length = shape.Return is ReturnRole.Sequence or ReturnRole.View && shape.ReturnCount == item.Index ? ReturnCountName : CountLocal(name);
                draft.Before.Add("var " + length + ": " + Raw(PointeeOf(item.Type)) + " = 0;");
                draft.Arguments.Add("&" + length);
                if (shape.ReturnCount == item.Index)
                {
                    draft.ReturnLength = length;
                }

                break;
            case ParamRole.TableSequence:
                string scratch = Unique(ScratchName, scope);
                Visible("[]const " + ZigNames.Of(_analysis.Tables[item.Table].Name));
                draft.Parameters.Add((item.Index, 2, scratch + ": []*anyopaque"));
                draft.Before.Add("std.debug.assert(" + scratch + ".len >= " + name + ".len);");
                draft.Before.Add("for (" + name + ", " + scratch + "[0.." + name + ".len]) |" + LocalPrefix + "value, *" + LocalPrefix + "slot| " + LocalPrefix + "slot.* = " + LocalPrefix + "value." + PointerName + ";");
                draft.Arguments.Add("@ptrCast(" + scratch + ".ptr)");
                break;
            case ParamRole.Plain when item.Sized:
                Visible(Projected(item.Type));
                string copied = SizedLocal(name);
                draft.Before.Add("var " + copied + " = @as(*const " + Raw(item.Type) + ", @ptrCast(&" + name + ")).*;");
                draft.Before.AddRange(SizeLines(item.Type, copied, 0));
                draft.Arguments.Add(copied);
                break;
            case ParamRole.ConstRef when item.Sized:
                TypeId constSized = PointeeOf(item.Type);
                Visible("*const " + Projected(constSized));
                draft.Before.Add("var " + SizedLocal(name) + " = @as(*const " + Raw(constSized) + ", @ptrCast(" + name + ")).*;");
                draft.Before.AddRange(SizeLines(constSized, SizedLocal(name), 0));
                draft.Arguments.Add("&" + SizedLocal(name));
                break;
            case ParamRole.OptionalRef when item.Sized:
                TypeId optionalSized = PointeeOf(item.Type);
                Visible("?*const " + Projected(optionalSized));
                draft.Before.Add("var " + SizedLocal(name) + ": " + Raw(optionalSized) + " = undefined;");
                draft.Before.Add("if (" + name + ") |" + LocalPrefix + "v| {");
                draft.Before.Add(Indent + SizedLocal(name) + " = @as(*const " + Raw(optionalSized) + ", @ptrCast(" + LocalPrefix + "v)).*;");
                draft.Before.AddRange(SizeLines(optionalSized, SizedLocal(name), 0).Select(line => Indent + line));
                draft.Before.Add("}");
                draft.Arguments.Add("if (" + name + " == null) null else &" + SizedLocal(name));
                break;
            case ParamRole.Plain:
                (string type, string argument) = Plain(item, name);
                Visible(type);
                draft.Arguments.Add(argument);
                break;
            case ParamRole.Text:
                Visible((item.Optional ? "?" : string.Empty) + "[:0]const u8");
                bool constant = _raw.IsConstPointer(Node(item.Type));
                string pointer = constant ? ".ptr" : ".ptr)";
                string open = constant ? string.Empty : "@constCast(";
                draft.Arguments.Add(item.Optional
                    ? "if (" + name + ") |" + LocalPrefix + "v| " + open + LocalPrefix + "v" + pointer + " else null"
                    : open + name + pointer);
                break;
            case ParamRole.TextSequence:
                Visible((item.ConstPointee ? "[]const " : "[]") + "u8");
                draft.Arguments.Add("@ptrCast(" + name + ".ptr)");
                break;
            case ParamRole.TextArray:
                Visible((item.ConstPointee ? "[]const " : "[]") + "[*:0]const u8");
                draft.Arguments.Add("@ptrCast(" + (_raw.IsConstPointer(Node(item.Type)) ? name + ".ptr" : "@constCast(" + name + ".ptr)") + ")");
                break;
            case ParamRole.Sequence:
                Sequence(shape, item, name, names, draft);
                break;
            case ParamRole.TextInOut:
                Visible("*" + (item.Optional ? "?" : string.Empty) + TextPointer);
                draft.Arguments.Add("@ptrCast(" + name + ")");
                break;
            case ParamRole.InOut:
                Visible("*" + Projected(PointeeOf(item.Type)));
                draft.Arguments.Add("@ptrCast(" + name + ")");
                break;
            case ParamRole.ConstRef:
                Visible("*const " + Projected(PointeeOf(item.Type)));
                draft.Arguments.Add("@ptrCast(" + name + ")");
                break;
            case ParamRole.OptionalRef:
                Visible("?*const " + Projected(PointeeOf(item.Type)));
                draft.Arguments.Add("@ptrCast(" + name + ")");
                break;
            case ParamRole.Tagged:
                TypeId tagged = PointeeOf(item.Type);
                string local = LocalPrefix + ZigNames.Bare(name) + "_tagged";
                Visible("*const " + Projected(tagged));
                draft.Before.Add("var " + local + " = @as(*const " + Raw(tagged) + ", @ptrCast(" + name + ")).*;");
                draft.Before.Add(local + "." + ZigNames.Of(item.TagField) + " = " + Number(item.TagValue) + ";");
                if (item.Sized)
                {
                    draft.Before.AddRange(SizeLines(tagged, local, 0));
                }

                draft.Arguments.Add("&" + local);
                break;
            case ParamRole.Typed:
                Visible((item.ConstPointee ? "*const " : "*") + ChosenType(item));
                draft.Arguments.Add("@ptrCast(" + name + ")");
                break;
            case ParamRole.TypedTable:
                Visible(_typed);
                draft.Arguments.Add("@ptrCast(@alignCast(" + name + "." + PointerName + "))");
                break;
            case ParamRole.Dropped:
                draft.Arguments.Add(Literal(item.Default!.Value));
                break;
            case ParamRole.Callback when slot is { Tabled: true } && TakesCallbackType(item):
                PassedCallback(shape, item, name, draft);
                break;
            case ParamRole.Callback:
                Callback(shape, item, name, names, draft);
                break;
            case ParamRole.Context when slot is { Tabled: true } && TakesCallbackType(shape.Params[item.Callback]):
                PassedContext(shape, item, names, draft);
                break;
            case ParamRole.Context:
                ParamShape called = shape.Params[item.Callback];
                int first = shape.Params
                    .Where(callback => callback.Role == ParamRole.Callback && callback.Context == item.Index)
                    .Min(callback => callback.Index);
                draft.Parameters.Add((Math.Min(item.Index, first), 0, name + ": anytype"));
                string boxed = !Boxed(called) ? "@ptrCast(@constCast(" + name + "))" : "@ptrCast(&" + HeldLocal(names[called.Index]) + ")";
                draft.Arguments.Add(called.Scope == CallbackScope.Replaced ? "if (" + name + ") |cd_kept| @ptrCast(@constCast(cd_kept)) else null" : boxed);
                break;
            case ParamRole.ContextSize:
                draft.Arguments.Add("@intCast(@sizeOf(@TypeOf(" + HeldLocal(names[item.Callback]) + ")))");
                break;
            case ParamRole.Out:
                Out(shape, item, name, names, item.Index == folded, draft);
                break;
            case ParamRole.Object:
                draft.Arguments.Add(slot!.ObjectArgument);
                break;
            case ParamRole.Table:
                TableShape table = _analysis.Tables[item.Table];
                Visible(ZigNames.Of(table.Name));
                draft.Arguments.Add(table.Form == TableForm.Context
                    ? "@ptrCast(@constCast(" + name + ".vtable))"
                    : "@ptrCast(@alignCast(" + name + ".ptr))");
                break;
            case ParamRole.TableContext:
                draft.Arguments.Add("@ptrCast(" + names[item.Callback] + ".ptr)");
                break;
        }
    }

    private void Counter(FunctionShape shape, ParamShape item, Dictionary<int, string> names, Draft draft)
    {
        foreach (ParamShape sequence in shape.Params)
        {
            if (sequence.Role is not (ParamRole.Sequence or ParamRole.TableSequence or ParamRole.TextSequence or ParamRole.TextArray)
                || sequence.Index == shape.EnumerateItems || (sequence.Count != item.Index && sequence.Written != item.Index))
            {
                continue;
            }

            bool pointer = Node(item.Type).Kind == TypeKind.Ptr;
            string local = CountLocal(names[item.Index]);
            string length = "@intCast(" + names[sequence.Index] + ".len)";
            if (sequence.Written == item.Index)
            {
                draft.Before.Add("var " + local + ": " + Raw(PointeeOf(item.Type)) + " = 0;");
                draft.Arguments.Add("&" + local);
            }
            else if (pointer)
            {
                draft.Before.Add("var " + local + ": " + Raw(PointeeOf(item.Type)) + " = " + length + ";");
                draft.Arguments.Add("&" + local);
            }
            else
            {
                draft.Arguments.Add(length);
            }

            return;
        }

        draft.Arguments.Add("0");
    }

    private void Sequence(FunctionShape shape, ParamShape item, string name, Dictionary<int, string> names, Draft draft)
    {
        string element = ElementOf(item.Type);
        string slice = (item.ConstPointee ? "[]const " : "[]") + element;
        draft.Parameters.Add((item.Index, 1, name + ": " + slice));
        draft.Arguments.Add("@ptrCast(" + Mutable(name + ".ptr", item.ConstPointee, item.Type) + ")");
        ParamShape counter = shape.Params[item.Count];
        int produced = item.Written >= 0 ? item.Written : counter.Type.Index >= 0 && Node(counter.Type).Kind == TypeKind.Ptr ? item.Count : -1;
        if (produced >= 0)
        {
            draft.Produced = name + "[0..@intCast(" + CountLocal(names[produced]) + ")]";
            draft.ProducedType = slice;
        }
    }

    private string Mutable(string pointer, bool constant, TypeId raw) =>
        constant && !_raw.IsConstPointer(Node(raw)) ? "@constCast(" + pointer + ")" : pointer;

    private (string Type, string Argument) Plain(ParamShape item, string name)
    {
        TypeNode node = Node(item.Type);
        if (item.Owner >= 0)
        {
            string owner = OwnerName(item.Owner);
            return item.Optional
                ? ("?" + owner, "if (" + name + ") |" + LocalPrefix + "v| " + LocalPrefix + "v." + HandleName + " else null")
                : (owner, name + "." + HandleName);
        }

        if (item.Bool)
        {
            return ("bool", node.Kind == TypeKind.Bool ? name : "@intFromBool(" + name + ")");
        }

        string enumeration = item.EnumKey.Length > 0 ? item.EnumKey : ProjectedEnumOf(item.Type);
        if (enumeration.Length > 0 && IsProjectedEnum(enumeration))
        {
            return (EnumName(enumeration), ToRawScalar(name, item.Type, enumeration, _flagsEnums.Contains(enumeration)));
        }

        if (IsStructType(item.Type))
        {
            return (Projected(item.Type), "@as(*const " + Raw(item.Type) + ", @ptrCast(&" + name + ")).*");
        }

        return (Projected(item.Type), name);
    }

    private string Literal(ConstNode constant) => constant.Kind switch
    {
        ConstKind.Null => "null",
        ConstKind.Float => ZigLiterals.Float(BitConverter.UInt64BitsToDouble((ulong)constant.Value), "f64"),
        ConstKind.Bool => constant.Value != 0 ? "true" : "false",
        _ => Number(constant.Value),
    };

    private void Out(FunctionShape shape, ParamShape item, string name, Dictionary<int, string> names, bool folded, Draft draft)
    {
        string local = CountLocal(name);
        TypeId pointee = PointeeOf(item.Type);
        bool owned = item.Owner >= 0;
        bool table = item.Table >= 0;
        if (item.StructOut)
        {
            draft.Before.Add("var " + local + ": ?*anyopaque = null;");
            draft.Arguments.Add("@ptrCast(&" + local + ")");
            if (!folded)
            {
                draft.Parameters.Add((item.Index, 1, name + ": *" + PointerType(item)));
                draft.Success.Add(name + ".* = @ptrCast(@alignCast(" + local + (item.Optional ? string.Empty : ".?") + "));");
                if (item.Optional)
                {
                    draft.Failure.Add(name + ".* = null;");
                }
            }

            return;
        }

        if (item.View)
        {
            draft.Before.Add("var " + local + ": ?*anyopaque = null;");
            draft.Arguments.Add("@ptrCast(&" + local + ")");
            if (!folded)
            {
                TypeId element = PointeeOf(pointee);
                string stored = name + ".* = " + ViewValue(element, local, ViewCount(shape, item, names)) + ";";
                draft.Parameters.Add((item.Index, 1, name + ": *" + ViewType(element)));
                draft.Success.Add(stored);
                draft.Failure.Add(item.Always ? stored : name + ".* = &.{};");
            }

            return;
        }

        if (item.TypedOut)
        {
            draft.Before.Add("var " + local + ": ?*anyopaque = null;");
            draft.Arguments.Add("@ptrCast(&" + local + ")");
            if (shape.Return == ReturnRole.Void)
            {
                draft.Produced = FoldedValue(item, name, out string chosen);
                draft.ProducedType = chosen;
            }

            return;
        }

        if (item.Text)
        {
            string text = (item.Optional ? "?" : string.Empty) + "[:0]const u8";
            draft.Before.Add("var " + local + ": [*c]const u8 = null;");
            draft.Arguments.Add("@ptrCast(&" + local + ")");
            if (!folded)
            {
                draft.Parameters.Add((item.Index, 1, name + ": *" + text));
                draft.After.Add(name + ".* = " + TextValue(local, item.Optional) + ";");
            }

            return;
        }

        if (!folded)
        {
            string type = item.TypedTable ? _typed : table ? ZigNames.Of(_analysis.Tables[item.Table].Name) : owned ? OwnerName(item.Owner) : Projected(pointee);
            draft.Parameters.Add((item.Index, 1, name + ": *" + type));
            if (!owned && !table && !item.TypedTable)
            {
                draft.Arguments.Add("@ptrCast(" + name + ")");
                return;
            }
        }

        if (item.TypedTable)
        {
            draft.Before.Add("var " + local + ": ?*anyopaque = null;");
        }
        else if (owned)
        {
            string handle = "?*" + RawPrefix + _raw.TypeName(_analysis.Owners[item.Owner].Key);
            draft.Before.Add("var " + local + ": " + handle + " = null;");
        }
        else if (table)
        {
            draft.Before.Add("var " + local + ": ?*const " + RawPrefix + _raw.TypeName(_analysis.Tables[item.Table].Key) + " = null;");
        }
        else
        {
            draft.Before.Add("var " + local + ": " + Projected(pointee) + " = undefined;");
        }

        draft.Arguments.Add("@ptrCast(&" + local + ")");
        if (folded)
        {
            if (item.Always && owned && !_analysis.Owners[item.Owner].IsHandle)
            {
                string released = LocalPrefix + "released";
                draft.Failure.Add("if (" + local + ") |" + LocalPrefix + "h| {");
                draft.Failure.Add(Indent + "var " + released + ": " + OwnerName(item.Owner) + " = .{ ." + HandleName + " = " + LocalPrefix + "h" + SourceField(item.Owner) + " };");
                draft.Failure.Add(Indent + released + "." + DeinitName + "();");
                draft.Failure.Add("}");
            }

            return;
        }

        string value = item.TypedTable
            ? FromPointer(LocalPrefix + "h")
            : owned
            ? ".{ ." + HandleName + " = " + Unconst(item.Owner, PointeeOf(item.Type), LocalPrefix + "h") + SourceField(item.Owner) + " }"
            : TableValue(_analysis.Tables[item.Table], LocalPrefix + "h", PointeeOf(pointee), string.Empty);
        draft.After.Add("if (" + local + ") |" + LocalPrefix + "h| " + name + ".* = " + value + ";");
    }

    private string FoldedValue(ParamShape item, string name, out string type)
    {
        string local = CountLocal(name);
        if (item.TypedTable)
        {
            type = _typed;
            return FromPointer(local + ".?");
        }

        if (item.Table >= 0)
        {
            TableShape table = _analysis.Tables[item.Table];
            type = ZigNames.Of(table.Name);
            return TableValue(table, local + ".?", PointeeOf(PointeeOf(item.Type)), string.Empty);
        }

        if (item.PointerOut)
        {
            type = PointerType(item);
            return "@ptrCast(@alignCast(" + local + (item.Optional ? string.Empty : ".?") + "))";
        }

        if (item.Text)
        {
            type = (item.Optional ? "?" : string.Empty) + "[:0]const u8";
            return TextValue(local, item.Optional);
        }

        if (item.Owner >= 0)
        {
            type = OwnerName(item.Owner);
            return type + "{ ." + HandleName + " = " + Unconst(item.Owner, PointeeOf(item.Type), local + ".?") + SourceField(item.Owner) + " }";
        }

        type = Projected(PointeeOf(item.Type));
        return local;
    }

    private string TableValue(TableShape table, string pointer, TypeId pointee, string context)
    {
        switch (table.Form)
        {
            case TableForm.Context:
                return ".{ .ptr = " + context + ", .vtable = " + pointer + " }";
            case TableForm.Object:
                StructDecl held = _module.Structs[Node(pointee).A];
                string first = ZigNames.Of(_module.Text(_module.Fields[held.Fields.Start].Name));
                return ".{ .ptr = @ptrCast(" + pointer + "), .vtable = " + pointer + ".*." + first + " }";
            default:
                return ".{ .ptr = @ptrCast(@constCast(" + pointer + ")), .vtable = " + pointer + " }";
        }
    }

    private string StatusBody(
        FunctionShape shape,
        StatusType status,
        EnumerateMode mode,
        int folded,
        bool oneSuccess,
        Dictionary<int, string> names,
        Draft draft,
        List<string> body,
        string call)
    {
        string valueType;
        string value;
        if (mode == EnumerateMode.Count)
        {
            valueType = draft.CountType!;
            value = CountLocal(names[shape.EnumerateCount]);
        }
        else if (mode == EnumerateMode.Items)
        {
            valueType = "[]" + draft.ItemType;
            value = names[shape.EnumerateItems] + "[0..@intCast(" + CountLocal(names[shape.EnumerateCount]) + ")]";
        }
        else if (!oneSuccess)
        {
            valueType = status.FromEnum ? EnumName(status.Key) : ZigNames.Of(status.Name);
            value = "@enumFromInt(" + Convert(LocalPrefix + "raw", KindOf(shape.RawReturn), StatusKind(status)) + ")";
        }
        else if (folded >= 0 && shape.Params[folded].View)
        {
            ParamShape viewed = shape.Params[folded];
            TypeId element = PointeeOf(PointeeOf(viewed.Type));
            valueType = ViewType(element);
            value = ViewValue(element, CountLocal(names[folded]), ViewCount(shape, viewed, names));
        }
        else if (folded >= 0)
        {
            value = FoldedValue(shape.Params[folded], names[folded], out valueType);
        }
        else if (draft.Produced is not null)
        {
            valueType = draft.ProducedType!;
            value = draft.Produced;
        }
        else
        {
            valueType = "void";
            value = string.Empty;
        }

        body.Add("const " + LocalPrefix + "raw = " + call + ";");
        body.Add("const " + LocalPrefix + "status: i64 = @intCast(" + LocalPrefix + "raw);");
        body.AddRange(draft.After);
        string code = status.HasMask ? "(" + LocalPrefix + "status & " + Number(status.Mask) + ")" : LocalPrefix + "status";
        List<string> tests = SuccessTests(code, shape.Successes, shape.StatusNonNegative);
        if (mode == EnumerateMode.Items && shape.EnumerateIncomplete is { } incomplete)
        {
            tests.Add(code + " == " + Number(incomplete));
        }

        string condition = tests.Count == 0 ? "false" : string.Join(" or ", tests);
        body.Add("if (!(" + condition + ")) {");
        body.AddRange(draft.Failure.Select(line => Indent + line));
        body.Add(Indent + "return " + ErrorOfPrefix + status.ErrorName + "(" + code + ");");
        body.Add("}");
        body.AddRange(draft.Success);
        if (value.Length > 0)
        {
            body.Add("return " + value + ";");
        }

        return ZigNames.Of(status.ErrorName) + "!" + valueType;
    }

    private string ReturnType(FunctionShape shape, bool voidReturn)
    {
        if (voidReturn)
        {
            return "void";
        }

        string optional = shape.ReturnOptional ? "?" : string.Empty;
        return shape.Return switch
        {
            ReturnRole.Owned => optional + OwnerName(shape.ReturnOwner),
            ReturnRole.Text => optional + "[:0]const u8",
            ReturnRole.Bool => "bool",
            ReturnRole.Enum => EnumName(shape.ReturnEnumKey),
            ReturnRole.Table => optional + ZigNames.Of(_analysis.Tables[shape.ReturnTable].Name),
            ReturnRole.Typed => optional + "*" + (shape.ReturnBytes ? "u8" : _typed),
            ReturnRole.Ref => optional + (shape.ReturnConst ? "*const " : "*") + Projected(PointeeOf(shape.RawReturn)),
            ReturnRole.TypedTable => optional + _typed,
            ReturnRole.Sequence => (shape.ReturnConst ? "[]const " : "[]") + ElementOf(shape.RawReturn),
            ReturnRole.View => ViewType(PointeeOf(shape.RawReturn)),
            _ => Projected(shape.RawReturn),
        };
    }

    private List<string> ReturnConversion(FunctionShape shape, string raw, string? length)
    {
        string bound = LocalPrefix + "value";
        switch (shape.Return)
        {
            case ReturnRole.Owned:
                return shape.ReturnOptional
                    ? ["return if (" + raw + ") |" + bound + "| .{ ." + HandleName + " = " + Unconst(shape.ReturnOwner, shape.RawReturn, bound) + SourceField(shape.ReturnOwner) + " } else null;"]
                    : ["return .{ ." + HandleName + " = " + Unconst(shape.ReturnOwner, shape.RawReturn, raw + ".?") + SourceField(shape.ReturnOwner) + " };"];
            case ReturnRole.Text:
                Helper("cdText", Function("fn cdText(cd_pointer: [*c]const u8) [:0]const u8", ["return std.mem.span(@as([*:0]const u8, @ptrCast(cd_pointer)));"]));
                return
                [
                    "const " + bound + " = " + raw + ";",
                    "return if (" + bound + " == null) " + (shape.ReturnOptional ? "null" : "\"\"") + " else cdText(@ptrCast(" + bound + "));",
                ];
            case ReturnRole.Bool:
                return [Node(shape.RawReturn).Kind == TypeKind.Bool ? "return " + raw + ";" : "return " + raw + " != 0;"];
            case ReturnRole.Enum:
                return ["return " + FromRawScalar(raw, shape.RawReturn, shape.ReturnEnumKey) + ";"];
            case ReturnRole.Table:
                TableShape table = _analysis.Tables[shape.ReturnTable];
                string value = TableValue(table, bound, PointeeOf(shape.RawReturn), string.Empty);
                return
                [
                    "const " + bound + " = " + raw + ";",
                    shape.ReturnOptional ? "return if (" + bound + " == null) null else " + value + ";" : "return " + value + ";",
                ];
            case ReturnRole.Typed:
            case ReturnRole.Ref:
                string held = raw + (shape.ReturnOptional ? string.Empty : ".?");
                bool discards = shape.Return == ReturnRole.Typed && _raw.IsConstPointer(Node(shape.RawReturn));
                return ["return @ptrCast(@alignCast(" + (discards ? "@constCast(" + held + ")" : held) + "));"];
            case ReturnRole.Sequence:
                string many = (shape.ReturnConst ? "[*]const " : "[*]") + ElementOf(shape.RawReturn);
                return
                [
                    "const " + bound + " = " + raw + ";",
                    "return if (" + bound + " == null) &.{} else @as(" + many + ", @ptrCast(@alignCast(" + bound + ")))[0..@intCast(" + length + ")];",
                ];
            case ReturnRole.View:
                return
                [
                    "const " + bound + " = " + raw + ";",
                    "return " + ViewValue(PointeeOf(shape.RawReturn), bound, length!) + ";",
                ];
            case ReturnRole.TypedTable:
                return shape.ReturnOptional
                    ? ["return if (" + raw + ") |" + bound + "| " + FromPointer(bound) + " else null;"]
                    : ["return " + FromPointer(raw + ".?") + ";"];
            default:
                string enumeration = ProjectedEnumOf(shape.RawReturn);
                if (enumeration.Length > 0)
                {
                    return ["return " + FromRawScalar(raw, shape.RawReturn, enumeration) + ";"];
                }

                if (IsStructType(shape.RawReturn))
                {
                    return
                    [
                        "const " + bound + " = " + raw + ";",
                        "return @as(*const " + Projected(shape.RawReturn) + ", @ptrCast(&" + bound + ")).*;",
                    ];
                }

                return ["return " + raw + ";"];
        }
    }

    private string FromPointer(string pointer)
    {
        const string helper = "cdFromPointer";
        var lines = new List<string>();
        foreach (TableShape table in _analysis.Tables.Where(table => table.Form is TableForm.Self or TableForm.Object))
        {
            string name = ZigNames.Of(table.Name);
            string raw = RawPrefix + _raw.TypeName(table.Key);
            string vtable = table.Form == TableForm.Self
                ? "@ptrCast(@alignCast(cd_pointer))"
                : "@as(*const *const " + raw + ", @ptrCast(@alignCast(cd_pointer))).*";
            lines.Add("if (" + HelperTypeName + " == " + name + ") return .{ ." + PointerName + " = cd_pointer, ." + VtableName + " = " + vtable + " };");
        }

        lines.Add("@compileError(" + ZigLiterals.Text("not a table of the self or object form") + ");");
        Helper(helper, Function("fn " + helper + "(comptime " + HelperTypeName + ": type, cd_pointer: *anyopaque) " + HelperTypeName, lines));
        return helper + "(" + _typed + ", @ptrCast(" + pointer + "))";
    }

    private static bool Boxed(ParamShape callback) => callback.Scope is CallbackScope.Call or CallbackScope.Copied;

    private static string HeldLocal(string callback) => LocalPrefix + ZigNames.Bare(callback) + "_held";

    private void Callback(FunctionShape shape, ParamShape item, string name, Dictionary<int, string> names, Draft draft)
    {
        string bare = ZigNames.Bare(name);
        string context = names[item.Context];
        string stem = "Cd" + Capitalize(bare);
        string contextType = stem + "Context";
        string held = stem + "Held";
        string trampoline = stem + "Trampoline";
        SigNode sig = _module.Sigs[Node(item.Type).A];
        int[] encoded = _module.TypeLists[sig.Params.Index];
        TypeId returned = sig.Return;
        bool voidReturn = Node(returned).Kind is TypeKind.Void or TypeKind.NoReturn;
        bool stops = item.Stop.Length > 0;
        bool replaced = item.Scope == CallbackScope.Replaced;
        var types = new List<string> { replaced ? "@typeInfo(@TypeOf(" + context + ")).optional.child" : "@TypeOf(" + context + ")" };
        var parameters = new List<string>();
        var prelude = new List<string>
        {
            !Boxed(item)
                ? "const cd_box: " + contextType + " = @ptrCast(@alignCast(cd_context.?));"
                : "const cd_box: *" + held + " = @ptrCast(@alignCast(cd_context.?));",
        };
        var invoked = new List<string> { !Boxed(item) ? "cd_box" : "cd_box.value" };
        var after = new List<string>();
        var emptied = new List<string>();
        for (int i = 0; i < encoded.Length; i++)
        {
            TypeId type = SigParam.Decode(encoded[i]).Type;
            string argument = "cd_arg" + i.ToString(CultureInfo.InvariantCulture);
            CallbackParamShape role = item.CallbackParams![i];
            if (i == item.ContextIndex)
            {
                parameters.Add("cd_context: " + Raw(type));
                continue;
            }

            parameters.Add(argument + ": " + _raw.SpellParameter(type, RawPrefix));
            int declared = types.Count;
            switch (role.Role)
            {
                case CallbackParamRole.Count:
                    break;
                case CallbackParamRole.TextSpan:
                    types.Add("[]const ?[*:0]const u8");
                    string count = "cd_arg" + role.Count.ToString(CultureInfo.InvariantCulture);
                    string decoded = argument + "_texts";
                    prelude.Add("const " + decoded + ": []const ?[*:0]const u8 = if (" + argument + " == null) &.{} else @as([*]const ?[*:0]const u8, @ptrCast(" + argument + "))[0..@intCast(" + count + ")];");
                    invoked.Add(decoded);
                    break;
                case CallbackParamRole.Text:
                    types.Add((role.Optional ? "?" : string.Empty) + "[:0]const u8");
                    invoked.Add(TextValue(argument, role.Optional));
                    break;
                case CallbackParamRole.StructRef:
                    types.Add((role.ConstPointee ? "*const " : "*") + Projected(PointeeOf(type)));
                    invoked.Add("@ptrCast(" + argument + ")");
                    break;
                case CallbackParamRole.Sequence:
                    string slice = (role.ConstPointee ? "[]const " : "[]") + ElementOf(type);
                    types.Add(slice);
                    string items = argument + "_items";
                    prelude.Add("const " + items + ": " + slice + " = if (" + argument + " == null) &.{} else @as(" + (role.ConstPointee ? "[*]const " : "[*]") + ElementOf(type) + ", @ptrCast(@alignCast(" + argument + ")))[0..@intCast(cd_arg" + role.Count.ToString(CultureInfo.InvariantCulture) + ")];");
                    invoked.Add(items);
                    break;
                case CallbackParamRole.Out:
                    CallbackOut(type, role, argument, types, prelude, invoked, after);
                    if (role.Owned)
                    {
                        string owner = argument + "_handle";
                        emptied.Add(EndAssigned(owner));
                    }

                    TypeId written = PointeeOf(type);
                    string store = SizedWriter(written) is { } writer
                        ? writer + "(" + argument + ", std.mem.zeroes(" + Raw(written) + "), @sizeOf(" + Raw(written) + "));"
                        : argument + ".* = std.mem.zeroes(@TypeOf(" + argument + ".*));";
                    emptied.Add(role.Optional ? "if (" + argument + " != null) " + store : store);
                    break;
                case CallbackParamRole.Handle:
                    string handle = OwnerName(role.Owner);
                    string wrapped = handle + "{ ." + HandleName + " = " + Unconst(role.Owner, type, argument + ".?") + " }";
                    types.Add((role.Optional ? "?" : string.Empty) + handle);
                    invoked.Add(role.Optional ? "if (" + argument + " == null) null else " + wrapped : wrapped);
                    break;
                case CallbackParamRole.Table:
                    TableShape passed = _analysis.Tables[role.Table];
                    string table = TableValue(passed, argument, PointeeOf(type), string.Empty);
                    types.Add((role.Optional ? "?" : string.Empty) + ZigNames.Of(passed.Name));
                    invoked.Add(role.Optional ? "if (" + argument + " == null) null else " + table : table);
                    break;
                case CallbackParamRole.TypedTable:
                    types.Add((role.Optional ? "?" : string.Empty) + _typed);
                    invoked.Add(role.Optional ? "if (" + argument + ") |cd_h| " + FromPointer("cd_h") + " else null" : FromPointer(argument + ".?"));
                    break;
                case CallbackParamRole.Typed:
                    types.Add((role.Optional ? "?" : string.Empty) + (role.ConstPointee ? "*const u8" : "*u8"));
                    invoked.Add("@ptrCast(" + argument + ")");
                    break;
                default:
                    types.Add(Projected(type));
                    invoked.Add(VisibleOf(type, argument));
                    break;
            }

            if (types.Count > declared)
            {
                types[declared] = ZigNames.Of(_analysis.CallbackParameterName(role, i)) + ": " + types[declared];
            }
        }

        if (item.ContextIndex >= encoded.Length)
        {
            parameters.Add("cd_context: ?*anyopaque");
        }

        string returnType = stops ? "bool" : Projected(returned);
        draft.Parameters.Add((item.Index, 1, "comptime " + name + ": fn (" + string.Join(", ", types) + ") " + returnType));
        string call = name + "(" + string.Join(", ", invoked) + ")";
        var lines = new List<string>(prelude);
        CallbackStatus? status = stops || voidReturn || emptied.Count == 0 ? null : item.Status;
        if (after.Count > 0 || status is not null)
        {
            lines.Add((voidReturn ? string.Empty : "const cd_result = ") + call + ";");
            call = "cd_result";
            if (status is { } checkedStatus)
            {
                lines.AddRange(FailedCallback(checkedStatus, returned, emptied, after.Count > 0));
            }

            lines.AddRange(after);
        }

        if (stops)
        {
            bool whenZero = item.Stop == StopWhenZero;
            lines.Add(Node(returned).Kind == TypeKind.Bool
                ? "return " + (whenZero ? string.Empty : "!") + call + ";"
                : "return if (" + call + ") " + (whenZero ? "1 else 0;" : "0 else 1;"));
        }
        else if (!voidReturn)
        {
            lines.AddRange(CallbackResult(returned, call, after.Count > 0));
        }
        else if (after.Count == 0)
        {
            lines.Add(call + ";");
        }

        draft.Before.Add("const " + contextType + " = " + types[0] + ";");
        if (Boxed(item) && shape.Params[item.Context].Callback == item.Index)
        {
            draft.Before.Add("const " + held + " = struct { value: " + contextType + ", sized: u8 = 0 };");
            draft.Before.Add("var " + HeldLocal(name) + " = " + held + "{ .value = " + context + " };");
        }

        draft.Before.Add("const " + trampoline + " = struct {");
        List<string> function = Function("fn call(" + string.Join(", ", parameters) + ") callconv(.c) " + Raw(returned), lines);
        draft.Before.AddRange(function.Select(line => Indent + line));
        draft.Before.Add("};");
        draft.Arguments.Add(replaced ? "if (" + context + " == null) null else &" + trampoline + ".call" : "&" + trampoline + ".call");
    }

    private List<string> CallbackResult(TypeId returned, string call, bool stored) =>
        stored && IsStructType(returned) ? ["return " + Sized(returned, "@as(*const " + Raw(returned) + ", @ptrCast(&cd_result)).*") + ";"] : RawResult(returned, call);

    private List<string> FailedCallback(CallbackStatus status, TypeId returned, List<string> emptied, bool stored)
    {
        string enumeration = ProjectedEnumOf(returned);
        string raw = enumeration.Length > 0 ? ToRawScalar("cd_result", returned, enumeration, _flagsEnums.Contains(enumeration)) : "cd_result";
        string value = "@as(i64, @intCast(" + raw + "))";
        string code = status.Mask is { } mask ? "(" + value + " & " + Number(mask) + ")" : value;
        List<string> tests = SuccessTests(code, status.Successes, status.NonNegative);
        return
        [
            "if (!(" + (tests.Count == 0 ? "false" : string.Join(" or ", tests)) + ")) {",
            .. emptied.Select(line => Indent + line),
            .. CallbackResult(returned, "cd_result", stored).Select(line => Indent + line),
            "}",
        ];
    }

    private static List<string> SuccessTests(string code, IReadOnlyList<Int128> successes, bool nonNegative)
    {
        List<string> tests = [.. successes.Select(success => code + " == " + Number(success))];
        if (nonNegative)
        {
            tests.Add(code + " >= 0");
        }

        return tests;
    }

    private static string EndAssigned(string owner) =>
        "if (!std.mem.allEqual(u8, std.mem.asBytes(&" + owner + "), 0)) " + owner + ".deinit();";

    private void CallbackOut(TypeId type, CallbackParamShape role, string argument, List<string> types, List<string> prelude, List<string> invoked, List<string> after)
    {
        TypeId pointee = PointeeOf(type);
        if (role.Owner >= 0)
        {
            string local = argument + "_handle";
            types.Add("*" + OwnerName(role.Owner));
            prelude.Add("var " + local + ": " + OwnerName(role.Owner) + " = undefined;");
            invoked.Add("&" + local);
            if (role.Owned)
            {
                prelude.Add("@memset(std.mem.asBytes(&" + local + "), 0);");
                string handed = argument + ".* = @ptrFromInt(@as(*const usize, @ptrCast(&" + local + ")).*)";
                after.Add(role.Optional ? "if (" + argument + " != null) {" : handed + ";");
                if (role.Optional)
                {
                    after.Add("    " + handed + ";");
                    after.Add("} else " + EndAssigned(local));
                }

                return;
            }

            string store = argument + ".* = " + local + "." + HandleName + ";";
            after.Add(role.Optional ? "if (" + argument + " != null) " + store : store);
            return;
        }

        if (role.Table >= 0)
        {
            TableShape held = _analysis.Tables[role.Table];
            string local = argument + "_table";
            types.Add("*" + ZigNames.Of(held.Name));
            prelude.Add("var " + local + ": " + ZigNames.Of(held.Name) + " = undefined;");
            invoked.Add("&" + local);
            string store = argument + ".* = @ptrCast(@alignCast(" + local + "." + PointerName + "));";
            after.Add(role.Optional ? "if (" + argument + " != null) " + store : store);
            return;
        }

        types.Add("*" + (role.Pointer ? (role.Optional ? "?" : string.Empty) + StructPointer(pointee) : Projected(pointee)));
        if (SizedWriter(pointee) is { } writer)
        {
            string sized = argument + "_sized";
            prelude.Add("var " + sized + " = std.mem.zeroes(" + Raw(pointee) + ");");
            invoked.Add("@ptrCast(&" + sized + ")");
            string write = writer + "(" + argument + ", " + sized + ", @sizeOf(" + Raw(pointee) + "));";
            after.Add(role.Optional ? "if (" + argument + " != null) " + write : write);
            return;
        }

        if (!role.Optional)
        {
            invoked.Add("@ptrCast(" + argument + ")");
            return;
        }

        string absent = argument + "_absent";
        prelude.Add("var " + absent + " = std.mem.zeroes(@TypeOf(" + argument + ".*));");
        invoked.Add("@ptrCast(if (" + argument + " == null) &" + absent + " else " + argument + ")");
    }

    private string Unconst(int owner, TypeId pointer, string value) =>
        _analysis.Owners[owner].IsHandle && _raw.IsConstPointer(Node(pointer)) ? "@constCast(" + value + ")" : value;

    private string TextValue(string argument, bool optional)
    {
        Helper("cdText", Function("fn cdText(cd_pointer: [*c]const u8) [:0]const u8", ["return std.mem.span(@as([*:0]const u8, @ptrCast(cd_pointer)));"]));
        return "if (" + argument + " == null) " + (optional ? "null" : "\"\"") + " else cdText(@ptrCast(" + argument + "))";
    }

    private string VisibleOf(TypeId type, string argument)
    {
        string enumeration = ProjectedEnumOf(type);
        if (enumeration.Length > 0)
        {
            return FromRawScalar(argument, type, enumeration);
        }

        return IsStructType(type) ? "@as(*const " + Projected(type) + ", @ptrCast(&" + argument + ")).*" : argument;
    }

    private List<string> RawResult(TypeId type, string call)
    {
        string enumeration = ProjectedEnumOf(type);
        if (enumeration.Length > 0)
        {
            return ["return " + ToRawScalar(call, type, enumeration, _flagsEnums.Contains(enumeration)) + ";"];
        }

        if (IsStructType(type))
        {
            return ["const cd_result = " + call + ";", "return " + Sized(type, "@as(*const " + Raw(type) + ", @ptrCast(&cd_result)).*") + ";"];
        }

        return ["return " + call + ";"];
    }
}
