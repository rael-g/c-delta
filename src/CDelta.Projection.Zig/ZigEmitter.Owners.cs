using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

internal sealed partial class ZigEmitter
{
    private const string SourceName = "source";

    private string _source = string.Empty;

    private string OwnerName(int owner) => ZigNames.Of(_analysis.TypeName(_analysis.Owners[owner].Key));

    private string SourceField(int owner) => _analysis.Owners[owner].SlotTable.Length > 0 ? ", ." + SourceName + " = " + _source : string.Empty;

    private void EmitOwner(int index)
    {
        OwnerInfo owner = _analysis.Owners[index];
        if (owner.ValueOwner)
        {
            return;
        }

        string name = OwnerName(index);
        bool slotted = owner.SlotTable.Length > 0;
        TableShape? source = slotted ? _analysis.Tables[_analysis.TableOf(owner.SlotTable)] : null;
        SlotShape? ending = source?.Releases.First(slot => slot.Field == owner.Release);
        FunctionShape release = ending?.Shape ?? ShapeOf(owner.Release);
        bool closes = release.Return == ReturnRole.Status && (slotted || !_raw.OmittedFunctions.Contains(owner.Release));
        var members = new List<(string Key, List<string> Lines)>();
        var reserved = new HashSet<string>(StringComparer.Ordinal) { HandleName, DeinitName };
        if (slotted)
        {
            reserved.Add(SourceName);
        }

        if (closes)
        {
            reserved.Add(CloseName);
        }

        var receivers = new List<(FunctionShape Shape, string Name, EnumerateMode Mode)>();
        foreach (FunctionShape shape in _analysis.Functions)
        {
            if (!shape.IsProjected || shape.Release || shape.Receiver != index || _refused.Contains(shape.Key))
            {
                continue;
            }

            List<(string Name, EnumerateMode Mode)> modes = ModesOf(shape);
            if (modes.Exists(mode => reserved.Contains(mode.Name)))
            {
                Refuse(shape.Key, DuplicateReason);
                continue;
            }

            reserved.UnionWith(modes.Select(mode => mode.Name));
            receivers.AddRange(modes.Select(mode => (shape, mode.Name, mode.Mode)));
        }

        string handleType = RawPrefix + _raw.TypeName(owner.Key);
        string releaseCall;
        string absent = string.Empty;
        if (ending is null)
        {
            releaseCall = RawPrefix + ZigNames.Of(owner.Release) + "(" + SelfName + "." + HandleName + ReleaseArguments(release) + ")";
        }
        else
        {
            string held = SelfName + "." + SourceName;
            string instance = SlotObject(source!).Replace(SelfName + ".", held + ".", StringComparison.Ordinal);
            IEnumerable<string> arguments = ending.Shape.Params.Select(item => item.Role == ParamRole.Object ? instance : SelfName + "." + HandleName);
            releaseCall = held + "." + VtableName + "." + ZigNames.Of(ending.Field) + ".?(" + string.Join(", ", arguments) + ")";
            absent = ending.Optional ? AbsentTest(source!, ending, held) : string.Empty;
        }

        if (closes)
        {
            List<string> closing = CloseMember(name, release, releaseCall);
            if (absent.Length > 0)
            {
                closing.InsertRange(1, [Indent + "if (" + absent + ") {", Indent + Indent + SelfName + ".* = undefined;", Indent + Indent + "return;", Indent + "}"]);
            }

            members.Add((owner.Release, closing));
            members.Add((owner.Release + " ", Function("pub fn " + DeinitName + "(" + SelfName + ": *" + name + ") void", [SelfName + "." + CloseName + "() catch {};"])));
        }
        else
        {
            bool returns = Node(release.RawReturn).Kind is not (TypeKind.Void or TypeKind.NoReturn);
            string ended = (returns ? "_ = " : string.Empty) + releaseCall + ";";
            List<string> body = absent.Length == 0 ? [ended] : ["if (!(" + absent + ")) {", Indent + ended, "}"];
            body.Add(SelfName + ".* = undefined;");
            members.Add((owner.Release, Function("pub fn " + DeinitName + "(" + SelfName + ": *" + name + ") void", body)));
        }

        foreach ((FunctionShape shape, string method, EnumerateMode mode) in receivers)
        {
            Member member = Build(shape, mode, reserved, null, name);
            List<string> lines = DocLines(shape.Key);
            lines.AddRange(Function("pub fn " + ZigNames.Of(method) + "(" + string.Join(", ", member.Parameters) + ") " + member.Return, member.Body));
            members.Add((shape.Key + "/" + method, lines));
        }

        List<string> type = DocLines(owner.Key);
        type.Add("pub const " + name + (slotted ? " = struct {" : " = extern struct {"));
        type.Add(Indent + HandleName + ": *" + handleType + ",");
        if (slotted)
        {
            type.Add(Indent + SourceName + ": " + ZigNames.Of(source!.Name) + ",");
        }
        foreach ((string _, List<string> lines) in members.OrderBy(member => member.Key, StringComparer.Ordinal))
        {
            type.Add(string.Empty);
            type.AddRange(lines.Select(line => line.Length == 0 ? line : Indent + line));
        }

        type.Add("};");
        _types.Add((name, Block(type, 0)));
    }

    private List<string> CloseMember(string name, FunctionShape release, string releaseCall)
    {
        StatusType status = _analysis.StatusTypes[release.Status];
        string code = status.HasMask ? "(" + LocalPrefix + "status & " + Number(status.Mask) + ")" : LocalPrefix + "status";
        var tests = release.Successes.Select(success => code + " == " + Number(success)).ToList();
        if (release.StatusNonNegative)
        {
            tests.Add(code + " >= 0");
        }

        return Function(
            "pub fn " + CloseName + "(" + SelfName + ": *" + name + ") " + ZigNames.Of(status.ErrorName) + "!void",
            [
                "const " + LocalPrefix + "status: i64 = @intCast(" + releaseCall + ");",
                SelfName + ".* = undefined;",
                "if (!(" + (tests.Count == 0 ? "false" : string.Join(" or ", tests)) + ")) {",
                Indent + "return " + ErrorOfPrefix + status.ErrorName + "(" + code + ");",
                "}",
            ]);
    }

    private string ReleaseArguments(FunctionShape release)
    {
        FunctionDecl function = _module.Functions[release.Function.Index];
        return string.Concat(Enumerable.Range(1, Math.Max(0, function.Params.Count - 1))
            .Select(i => ", std.mem.zeroes(" + _raw.SpellParameter(_module.Params[function.Params.Start + i].Type, RawPrefix) + ")"));
    }

    private FunctionShape ShapeOf(string key)
    {
        foreach (FunctionShape shape in _analysis.Functions)
        {
            if (shape.Key == key)
            {
                return shape;
            }
        }

        throw new InvalidOperationException("the release function " + key + " is not in the analysis");
    }

    private void EmitValueOwner(OwnerInfo owner)
    {
        StructDecl declaration = _module.Structs[_module.StructsByKey[owner.Key].Index];
        FieldDecl release = Enumerable.Range(0, declaration.Fields.Count)
            .Select(i => _module.Fields[declaration.Fields.Start + i])
            .First(field => _module.Text(field.Name) == owner.Release);
        TypeId returned = _module.Sigs[Node(release.Type).A].Return;
        string discard = Node(returned).Kind is TypeKind.Void or TypeKind.NoReturn ? string.Empty : "_ = ";
        List<string> lines = Function(
            "pub fn " + DeinitName + "(value: *" + RawPrefix + _raw.TypeName(owner.Key) + ") void",
            [discard + "value." + ZigNames.Of(owner.Release) + ".?(value." + ZigNames.Of(owner.ValueField) + ");"]);
        _functions.Add((owner.Key, Block(lines, 0)));
    }
}
