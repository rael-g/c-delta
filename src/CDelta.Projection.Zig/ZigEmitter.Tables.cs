using System.Globalization;
using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

internal sealed partial class ZigEmitter
{
    private const string SizedWriterPrefix = "cdWrite";
    private const string SizedReturnPrefix = "cdSized";

    private const string PointerName = "ptr";
    private const string VtableName = "vtable";
    private const string ImplementName = "implement";

    private void EmitTable(TableShape table)
    {
        string name = ZigNames.Of(table.Name);
        string raw = RawPrefix + _raw.TypeName(table.Key);
        var reserved = new HashSet<string>(StringComparer.Ordinal) { PointerName, VtableName, ImplementName };
        var slots = new List<SlotShape>();
        foreach (SlotShape slot in table.Slots)
        {
            if (IsUnplaced(slot.Shape))
            {
                continue;
            }

            if (reserved.Add(ZigNames.Bare(slot.Method)))
            {
                slots.Add(slot);
            }
            else
            {
                Refuse(table.Key + "." + slot.Field, DuplicateReason);
            }
        }

        List<string> lines = DocLines(table.Key);
        lines.Add("pub const " + name + " = struct {");
        lines.Add(Indent + PointerName + ": *anyopaque,");
        lines.Add(Indent + VtableName + ": *const " + raw + ",");
        foreach (SlotShape slot in slots)
        {
            lines.Add(string.Empty);
            lines.AddRange(Forward(table, slot, name, reserved).Select(line => line.Length == 0 ? line : Indent + line));
        }

        List<SlotShape> gathering = slots.FindAll(slot => !slot.LeftNull && slot.Shape.Params.Exists(item => item.Role == ParamRole.TableSequence));
        _unimplemented.AddRange(gathering.Select(slot => new Refusal(table.Key + "." + slot.Field, GatheringReason)));
        if (table.Implementable && table.Slots.TrueForAll(slot => slot.LeftNull || slots.Contains(slot)) && gathering.Count == 0)
        {
            lines.Add(string.Empty);
            lines.AddRange(Implement(table, reserved).Select(line => line.Length == 0 ? line : Indent + line));
        }

        lines.Add("};");
        _types.Add((name, Block(lines, 0)));
    }

    private const string GatheringReason = "sequence of tables";

    private readonly List<Refusal> _unimplemented = [];

    private string SlotObject(TableShape table) => table.Form switch
    {
        TableForm.ContextField => SelfName + "." + VtableName + "." + ZigNames.Of(table.ContextField),
        _ => "@ptrCast(@alignCast(" + SelfName + "." + PointerName + "))",
    };

    private List<string> Forward(TableShape table, SlotShape slot, string name, HashSet<string> reserved)
    {
        string field = ZigNames.Of(slot.Field);
        var call = new SlotCall(args => SelfName + "." + VtableName + "." + field + ".?(" + string.Join(", ", args) + ")", SlotObject(table), Tabled: true);
        _source = SelfName;
        Member member = Build(slot.Shape, EnumerateMode.None, reserved, call, name);
        _source = string.Empty;
        if (slot.Optional)
        {
            member = member with { Return = Nullable(member.Return) };
        }

        var parameters = new List<string> { SelfName + ": " + name };
        parameters.AddRange(member.Parameters);
        var body = new List<string>();
        if (slot.Optional)
        {
            body.Add("if (" + AbsentTest(table, slot, SelfName) + ") {");
            body.AddRange(Absent(slot.Shape, member).Select(line => Indent + line));
            body.Add("}");
        }

        body.AddRange(member.Body);
        return Function("pub fn " + ZigNames.Of(ZigNames.Bare(slot.Method)) + "(" + string.Join(", ", parameters) + ") " + member.Return, body);
    }

    private string AbsentTest(TableShape table, SlotShape slot, string value)
    {
        var absent = new List<string>();
        if (table.SizeField.Length > 0)
        {
            absent.Add("@offsetOf(" + RawPrefix + _raw.TypeName(table.Key) + ", " + ZigLiterals.Text(slot.Field) + ") + @sizeOf(usize) > " + value + "." + VtableName + "." + ZigNames.Of(table.SizeField));
        }

        absent.Add(value + "." + VtableName + "." + ZigNames.Of(slot.Field) + " == null");
        return string.Join(" or ", absent);
    }

    private string Nullable(string type)
    {
        int start = type.IndexOf('!', StringComparison.Ordinal) + 1;
        return HoldsPointer(type[start..]) ? type[..start] + "?" + type[start..] : type;
    }

    private bool HoldsPointer(string payload) => payload.StartsWith('*')
        || Enumerable.Range(0, _analysis.Owners.Count).Any(owner => !_analysis.Owners[owner].ValueOwner && OwnerName(owner) == payload)
        || _analysis.Tables.Exists(table => ZigNames.Of(table.Name) == payload);

    private static List<string> Absent(FunctionShape shape, Member member)
    {
        var lines = new List<string>();
        string type = member.Return;
        int mark = type.IndexOf('!', StringComparison.Ordinal);
        string payload = mark < 0 ? type : type[(mark + 1)..];
        if (payload == "void")
        {
            lines.Add("return;");
            return lines;
        }

        string value = payload switch
        {
            "bool" => "false",
            "[:0]const u8" => "\"\"",
            _ when payload.StartsWith('?') => "null",
            _ when payload.StartsWith('[') && !char.IsAsciiDigit(payload[1]) => "&.{}",
            _ when shape.Return == ReturnRole.Enum && shape.ReturnEnumFlags => ".{}",
            _ => "std.mem.zeroes(" + payload + ")",
        };
        lines.Add("return " + value + ";");
        return lines;
    }

    private List<string> Implement(TableShape table, HashSet<string> reserved)
    {
        var scope = new HashSet<string>(reserved, StringComparer.Ordinal);
        string type = Unique(TypedName, scope);
        string raw = RawPrefix + _raw.TypeName(table.Key);
        List<string> body = Trampolines(table, type, true);
        return Function("pub fn " + ImplementName + "(comptime " + type + ": type) *const " + raw, body);
    }

    private string SlotPointer(SlotShape slot, string type, string holder) =>
        slot.LeftNull ? "null" : "if (@hasDecl(" + type + ", " + ZigLiterals.Text(ZigNames.Bare(slot.Method)) + ")) &" + holder + "." + TrampolineName(slot) + " else null";

    private static string TrampolineName(SlotShape slot) => LocalPrefix + slot.Field;

    private List<string> Trampolines(TableShape table, string type, bool tableValue)
    {
        var lines = new List<string> { "const CdTrampolines = struct {" };
        foreach (SlotShape slot in table.Slots.Where(slot => !slot.LeftNull))
        {
            lines.AddRange(Trampoline(slot, type).Select(line => line.Length == 0 ? line : Indent + line));
        }

        if (tableValue)
        {
            string raw = RawPrefix + _raw.TypeName(table.Key);
            StructDecl declaration = _module.Structs[_module.StructsByKey[table.Key].Index];
            var values = new List<string>();
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl field = _module.Fields[declaration.Fields.Start + i];
                string name = _module.Text(field.Name);
                SlotShape? slot = table.Slots.FirstOrDefault(item => item.Field == name);
                string value = slot is not null ? SlotPointer(slot, type, "@This()")
                    : name == table.SizeField ? "@intCast(@sizeOf(" + raw + "))"
                    : "std.mem.zeroes(" + Raw(field.Type) + ")";
                values.Add("." + ZigNames.Of(name) + " = " + value + ",");
            }

            lines.Add(Indent + "const table: " + raw + " = .{");
            lines.AddRange(values.Select(line => Indent + Indent + line));
            lines.Add(Indent + "};");
        }

        lines.Add("};");
        if (tableValue)
        {
            lines.Add("return &CdTrampolines.table;");
        }

        return lines;
    }

    private List<string> Trampoline(SlotShape slot, string type)
    {
        FunctionShape shape = slot.Shape;
        SigNode sig = _module.Sigs[Node(slot.Type).A];
        int[] encoded = _module.TypeLists[sig.Params.Index];
        var parameters = new List<string>();
        var prelude = new List<string>();
        var arguments = new List<string>();
        var stores = new List<string>();
        var ended = new List<string>();
        IEnumerable<string> Unasked(string argument, string store, string end) =>
            ["if (" + argument + " != null) {", Indent + store, "} else " + end];
        string self = LocalPrefix + "self";
        int folded = shape.Return == ReturnRole.Status && shape.Successes.Count == 1 && !shape.StatusNonNegative && shape.Params.Count(item => item.Role == ParamRole.Out) == 1
            ? shape.Params.First(item => item.Role == ParamRole.Out).Index
            : -1;
        string foldedStore = string.Empty;
        string returnedOut = string.Empty;
        string Argument(int index) => LocalPrefix + "a" + index.ToString(CultureInfo.InvariantCulture);
        string Guard(ParamShape item, string argument, string store) => item.Optional ? "if (" + argument + " != null) " + store : store;
        string Emptied(ParamShape item)
        {
            string argument = Argument(item.Index);
            TypeId pointee = PointeeOf(SigParam.Decode(encoded[item.Index]).Type);
            return SizedWriter(pointee) is { } writer
                ? writer + "(" + argument + ", std.mem.zeroes(" + Raw(pointee) + "), @sizeOf(" + Raw(pointee) + "));"
                : argument + ".* = std.mem.zeroes(@TypeOf(" + argument + ".*));";
        }

        List<string> emptied = [.. shape.Outputs.Select(item => Guard(item, Argument(item.Index), Emptied(item)))];
        foreach (ParamShape item in shape.Params)
        {
            string argument = Argument(item.Index);
            TypeId parameter = SigParam.Decode(encoded[item.Index]).Type;
            parameters.Add(argument + ": " + _raw.SpellParameter(parameter, RawPrefix));
            switch (item.Role)
            {
                case ParamRole.Callback:
                    arguments.Add(ImplementedCallback(shape, item, argument, Argument(item.Context)));
                    break;
                case ParamRole.Object:
                    string cast = Node(parameter).Kind == TypeKind.Ptr && _raw.IsConstPointer(Node(parameter)) ? "@constCast(" + argument + ")" : argument;
                    prelude.Add("const " + self + ": *" + type + " = @ptrCast(@alignCast(" + cast + "));");
                    break;
                case ParamRole.Plain:
                    arguments.Add(Incoming(item, argument));
                    break;
                case ParamRole.Text:
                    arguments.Add(TextValue(argument, item.Optional));
                    break;
                case ParamRole.TextInOut:
                    arguments.Add(_raw.IsConstPointer(Node(parameter)) ? "@ptrCast(@constCast(" + argument + "))" : "@ptrCast(" + argument + ")");
                    break;
                case ParamRole.InOut or ParamRole.ConstRef or ParamRole.OptionalRef or ParamRole.Tagged or ParamRole.Typed:
                    arguments.Add("@ptrCast(" + argument + ")");
                    break;
                case ParamRole.Out:
                    TypeId pointee = PointeeOf(parameter);
                    if (item.TypedOut && shape.Return == ReturnRole.Void)
                    {
                        returnedOut = argument;
                    }
                    else if (SizedWriter(pointee) is { } writer)
                    {
                        string sized = argument + "_sized";
                        if (item.Index == folded)
                        {
                            foldedStore = writer + "(" + argument + ", " + Outgoing(item, pointee, "cd_value") + ", @sizeOf(" + Raw(pointee) + "));";
                            break;
                        }

                        prelude.Add("var " + sized + " = std.mem.zeroes(" + Raw(pointee) + ");");
                        arguments.Add("@ptrCast(&" + sized + ")");
                        stores.Add(Guard(item, argument, writer + "(" + argument + ", " + sized + ", @sizeOf(" + Raw(pointee) + "));"));
                    }
                    else if (item.Index == folded)
                    {
                        foldedStore = argument + ".* = " + Outgoing(item, pointee, "cd_value") + ";";
                    }
                    else if (item.Owner >= 0)
                    {
                        string owned = argument + "_owned";
                        prelude.Add("var " + owned + ": " + OwnerName(item.Owner) + " = undefined;");
                        if (item.OwnedOut)
                        {
                            prelude.Add("@memset(std.mem.asBytes(&" + owned + "), 0);");
                            ended.Add(EndAssigned(owned));
                        }

                        arguments.Add("&" + owned);
                        string store = argument + ".* = " + owned + "." + HandleName + ";";
                        if (item.OwnedOut && item.Optional)
                        {
                            stores.AddRange(Unasked(argument, store, EndAssigned(owned)));
                        }
                        else
                        {
                            stores.Add(Guard(item, argument, store));
                        }
                    }
                    else if (item.Table >= 0)
                    {
                        string outgoing = argument + "_table";
                        prelude.Add("var " + outgoing + ": " + ZigNames.Of(_analysis.Tables[item.Table].Name) + " = undefined;");
                        arguments.Add("&" + outgoing);
                        stores.Add(Guard(item, argument, argument + ".* = " + Outgoing(item, pointee, outgoing) + ";"));
                    }
                    else if (item.Optional)
                    {
                        string absent = argument + "_absent";
                        prelude.Add("var " + absent + " = std.mem.zeroes(@TypeOf(" + argument + ".*));");
                        arguments.Add("@ptrCast(if (" + argument + " == null) &" + absent + " else " + argument + ")");
                    }
                    else
                    {
                        arguments.Add("@ptrCast(" + argument + ")");
                    }

                    break;
                case ParamRole.ReturnCount:
                    stores.Add(Guard(item, argument, argument + ".* = @intCast(cd_value.len);"));
                    break;
                case ParamRole.Table:
                    TableShape held = _analysis.Tables[item.Table];
                    string context = item.Context >= 0 ? Argument(item.Context) + ".?" : string.Empty;
                    arguments.Add(TableValue(held, argument, PointeeOf(parameter), context));
                    break;
                case ParamRole.Sequence:
                    string element = ElementOf(item.Type);
                    string many = (item.ConstPointee ? "[*]const " : "[*]") + element;
                    arguments.Add("if (" + argument + " == null) &.{} else @as(" + many + ", @ptrCast(" + argument + "))[0..@intCast(" + Argument(item.Count) + ")]");
                    break;
                default:
                    break;
            }
        }

        string call = self + "." + ZigNames.Of(ZigNames.Bare(slot.Method)) + "(" + string.Join(", ", arguments) + ")";
        TypeId returned = sig.Return;
        bool voidReturn = Node(returned).Kind is TypeKind.Void or TypeKind.NoReturn;
        var body = new List<string>();
        if (shape.OptionalReceiver is { } receiver)
        {
            string fallback = voidReturn ? "return;"
                : shape.Return == ReturnRole.Status ? "return " + Number(_analysis.StatusTypes[shape.Status].FirstError(shape.StatusNonNegative)) + ";"
                : "return " + Sized(returned, "std.mem.zeroes(" + Raw(returned) + ")") + ";";
            body.Add("if (" + Argument(receiver.Index) + " == null) {");
            body.AddRange(emptied.Select(line => Indent + line));
            body.Add(Indent + fallback);
            body.Add("}");
        }

        body.AddRange(prelude);
        if (shape.Return == ReturnRole.Status)
        {
            StatusType status = _analysis.StatusTypes[shape.Status];
            bool several = shape.Successes.Count != 1 || shape.StatusNonNegative;
            string payload = folded >= 0 && shape.Params[folded].PointerOut ? PointerType(shape.Params[folded])
                : folded >= 0 ? OutType(shape.Params[folded], PointeeOf(SigParam.Decode(encoded[folded]).Type))
                : several ? (status.FromEnum ? EnumName(status.Key) : ZigNames.Of(status.Name)) : "void";
            body.Add("const cd_result: " + ZigNames.Of(status.ErrorName) + "!" + payload + " = " + call + ";");
            body.Add("if (cd_result) |" + (payload == "void" ? "_" : "cd_value") + "| {");
            var success = new List<string>(stores);
            if (foldedStore.Length > 0)
            {
                ParamShape given = shape.Params[folded];
                string argument = Argument(given.Index);
                if (given.OwnedOut && given.Optional)
                {
                    success.AddRange(Unasked(argument, foldedStore, "{"));
                    success.AddRange([Indent + "var cd_unasked = cd_value;", Indent + "cd_unasked.deinit();", "}"]);
                }
                else
                {
                    success.Add(Guard(given, argument, foldedStore));
                }
            }

            success.Add("return " + (several && folded < 0
                ? Convert("@intFromEnum(cd_value)", StatusKind(status), KindOf(returned))
                : Number(shape.Successes.Count > 0 ? shape.Successes[0] : 0)) + ";");
            body.AddRange(success.Select(line => Indent + line));
            body.Add("} else |cd_error| {");
            body.AddRange(ended.Concat(emptied).Select(line => Indent + line));
            body.Add(Indent + "return " + CodeOf(status, Raw(returned)) + "(cd_error);");
            body.Add("}");
        }
        else if (returnedOut.Length > 0)
        {
            ParamShape typed = shape.Params.First(item => Argument(item.Index) == returnedOut);
            string store = returnedOut + ".* = @ptrCast(" + call + ");";
            body.AddRange(typed.Optional
                ? ["const cd_given = " + call + ";", "if (" + returnedOut + " != null) " + returnedOut + ".* = @ptrCast(cd_given);"]
                : [store]);
            body.AddRange(stores);
        }
        else if (voidReturn)
        {
            body.Add(call + ";");
            body.AddRange(stores);
        }
        else
        {
            if (stores.Count > 0 || shape.Return == ReturnRole.Sequence)
            {
                body.Add("const cd_value = " + call + ";");
                body.AddRange(stores);
                call = "cd_value";
            }

            body.AddRange(Returned(shape, returned, call));
        }

        return Function("fn " + TrampolineName(slot) + "(" + string.Join(", ", parameters) + ") callconv(.c) " + Raw(returned), body);
    }

    private string? SizedWriter(TypeId type)
    {
        if (Node(type).Kind != TypeKind.Struct || !_analysis.WritesWithinSize(type))
        {
            return null;
        }

        StructDecl declaration = _module.Structs[Node(type).A];
        string key = _module.Text(declaration.Key);
        string name = SizedWriterPrefix + _analysis.TypeName(key);
        if (_helpers.ContainsKey(name))
        {
            return name;
        }

        string raw = Raw(type);
        bool sized = _analysis.SizeFields.TryGetValue(key, out int size) && size >= 0;
        var lines = new List<string>
        {
            "var cd_copy = cd_value;",
            (sized ? "var" : "const") + " cd_length: usize = @min(cd_limit, @sizeOf(" + raw + "));",
        };
        if (sized)
        {
            string field = _module.Text(_module.Fields[declaration.Fields.Start + size].Name);
            string held = "cd_copy." + ZigNames.Of(field);
            lines.Add("if (cd_length < @offsetOf(" + raw + ", " + ZigLiterals.Text(field) + ") + @sizeOf(@TypeOf(" + held + "))) return;");
            lines.Add(held + " = cd_target." + ZigNames.Of(field) + ";");
            lines.Add("cd_length = if (" + held + " <= 0) 0 else @min(cd_length, std.math.cast(usize, " + held + ") orelse cd_length);");
        }

        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + i];
            if (_analysis.WritesWithinSize(field.Type))
            {
                string member = ZigNames.Of(_module.Text(field.Name));
                lines.AddRange(HeldWrites(field.Type, "cd_target." + member, "cd_copy." + member, 0));
            }
        }

        lines.Add("@memcpy(std.mem.asBytes(cd_target)[0..cd_length], std.mem.asBytes(&cd_copy)[0..cd_length]);");
        Helper(name, Function("fn " + name + "(cd_target: *" + raw + ", cd_value: " + raw + ", cd_limit: usize) void", lines));
        return name;
    }

    private List<string> HeldWrites(TypeId type, string target, string value, int depth)
    {
        string suffix = depth.ToString(CultureInfo.InvariantCulture);
        if (Node(type).Kind == TypeKind.Array)
        {
            string index = "cd_index" + suffix;
            return
            [
                "for (0.." + Node(type).B.ToString(CultureInfo.InvariantCulture) + ") |" + index + "| {",
                .. HeldWrites(new TypeId(Node(type).A), target + "[" + index + "]", value + "[" + index + "]", depth + 1).Select(line => Indent + line),
                "}",
            ];
        }

        string writer = SizedWriter(type)!;
        string offset = "cd_offset" + suffix;
        string end = "cd_end" + suffix;
        return
        [
            "{",
            Indent + "const " + offset + " = @intFromPtr(&" + target + ") - @intFromPtr(cd_target);",
            Indent + "if (" + offset + " < cd_length) {",
            Indent + Indent + writer + "(&" + target + ", " + value + ", cd_length - " + offset + ");",
            Indent + Indent + "const " + end + " = @min(" + offset + " + @sizeOf(" + Raw(type) + "), cd_length);",
            Indent + Indent + "@memcpy(std.mem.asBytes(&cd_copy)[" + offset + ".." + end + "], std.mem.asBytes(cd_target)[" + offset + ".." + end + "]);",
            Indent + "}",
            "}",
        ];
    }

    private string Sized(TypeId type, string expression)
    {
        if (Node(type).Kind != TypeKind.Struct || !_analysis.ReturnsSize(type))
        {
            return expression;
        }

        string name = SizedReturnPrefix + _analysis.TypeName(_module.Text(_module.Structs[Node(type).A].Key));
        if (!_helpers.ContainsKey(name))
        {
            string raw = Raw(type);
            Helper(name, Function("fn " + name + "(cd_value: " + raw + ") " + raw, ["var cd_copy = cd_value;", .. SizeLines(type, "cd_copy", 0), "return cd_copy;"]));
        }

        return name + "(" + expression + ")";
    }

    private string OutType(ParamShape item, TypeId pointee) =>
        item.Table >= 0 ? ZigNames.Of(_analysis.Tables[item.Table].Name) : item.Owner >= 0 ? OwnerName(item.Owner) : Projected(pointee);

    private static string Outgoing(ParamShape item, TypeId pointee, string value) =>
        item.Table >= 0 ? "@ptrCast(@alignCast(" + value + "." + PointerName + "))"
        : item.Owner >= 0 ? value + "." + HandleName
        : "@as(*const @TypeOf(" + "cd_a" + item.Index.ToString(CultureInfo.InvariantCulture) + ".*), @ptrCast(&" + value + ")).*";

    private string UnheldSource(int owner) => _analysis.Owners[owner].SlotTable.Length > 0 ? ", ." + SourceName + " = undefined" : string.Empty;

    private string Incoming(ParamShape item, string argument)
    {
        if (item.Owner >= 0)
        {
            string owner = OwnerName(item.Owner);
            return item.Optional
                ? "if (" + argument + ") |cd_h| " + owner + "{ ." + HandleName + " = " + Unconst(item.Owner, item.Type, "cd_h") + UnheldSource(item.Owner) + " } else null"
                : ".{ ." + HandleName + " = " + Unconst(item.Owner, item.Type, argument + ".?") + UnheldSource(item.Owner) + " }";
        }

        if (item.Bool)
        {
            return Node(item.Type).Kind == TypeKind.Bool ? argument : argument + " != 0";
        }

        string enumeration = item.EnumKey.Length > 0 ? item.EnumKey : ProjectedEnumOf(item.Type);
        return enumeration.Length > 0 && IsProjectedEnum(enumeration)
            ? FromRawScalar(argument, item.Type, enumeration)
            : VisibleOf(item.Type, argument);
    }

    private List<string> Returned(FunctionShape shape, TypeId returned, string call)
    {
        switch (shape.Return)
        {
            case ReturnRole.Owned:
                return shape.ReturnOptional
                    ? ["return if (" + call + ") |cd_h| cd_h." + HandleName + " else null;"]
                    : ["return " + call + "." + HandleName + ";"];
            case ReturnRole.Bool:
                return ["return " + (Node(returned).Kind == TypeKind.Bool ? call : "@intFromBool(" + call + ")") + ";"];
            case ReturnRole.Enum:
                return ["return " + ToRawScalar(call, returned, shape.ReturnEnumKey, _flagsEnums.Contains(shape.ReturnEnumKey)) + ";"];
            case ReturnRole.Table:
                return ["return @ptrCast(@alignCast(" + call + "." + PointerName + "));"];
            case ReturnRole.Ref:
                return ["return @ptrCast(" + call + ");"];
            case ReturnRole.Sequence:
                return ["return @ptrCast(@constCast(" + call + ".ptr));"];
            default:
                return RawResult(returned, call);
        }
    }
}
