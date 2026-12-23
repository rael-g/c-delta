using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

internal sealed partial class ZigEmitter
{
    private string OwnerName(int owner) => ZigNames.Of(_analysis.TypeName(_analysis.Owners[owner].Key));

    private void EmitOwner(int index)
    {
        OwnerInfo owner = _analysis.Owners[index];
        if (owner.ValueOwner)
        {
            return;
        }

        string name = OwnerName(index);
        FunctionShape release = ShapeOf(owner.Release);
        bool closes = release.Return == ReturnRole.Status && !_raw.OmittedFunctions.Contains(owner.Release);
        var members = new List<(string Key, List<string> Lines)>();
        var reserved = new HashSet<string>(StringComparer.Ordinal) { HandleName, DeinitName };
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
        string arguments = ReleaseArguments(release);
        string releaseCall = RawPrefix + ZigNames.Of(owner.Release) + "(" + SelfName + "." + HandleName + arguments + ")";
        if (closes)
        {
            members.Add((owner.Release, CloseMember(name, release, releaseCall)));
            members.Add((owner.Release + " ", Function("pub fn " + DeinitName + "(" + SelfName + ": *" + name + ") void", [SelfName + "." + CloseName + "() catch {};"])));
        }
        else
        {
            bool returns = Node(release.RawReturn).Kind is not (TypeKind.Void or TypeKind.NoReturn);
            members.Add((owner.Release, Function("pub fn " + DeinitName + "(" + SelfName + ": *" + name + ") void", [(returns ? "_ = " : string.Empty) + releaseCall + ";", SelfName + ".* = undefined;"])));
        }

        foreach ((FunctionShape shape, string method, EnumerateMode mode) in receivers)
        {
            Member member = Build(shape, mode, reserved, null, name);
            List<string> lines = DocLines(shape.Key);
            lines.AddRange(Function("pub fn " + ZigNames.Of(method) + "(" + string.Join(", ", member.Parameters) + ") " + member.Return, member.Body));
            members.Add((shape.Key + "/" + method, lines));
        }

        List<string> type = DocLines(owner.Key);
        type.Add("pub const " + name + " = extern struct {");
        type.Add(Indent + HandleName + ": *" + handleType + ",");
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
