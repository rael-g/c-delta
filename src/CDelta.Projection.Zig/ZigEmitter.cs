using System.Globalization;
using System.Text;
using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.Zig;

internal sealed partial class ZigEmitter
{
    private const string Indent = "    ";
    private const string RawPrefix = "raw.";
    private const string RawImport = "raw";
    private const string StdImport = "std";
    private const string HandleName = "handle";
    private const string SelfName = "self";
    private const string DeinitName = "deinit";
    private const string CloseName = "close";
    private const string UnknownName = "Unknown";
    private const string DuplicateReason = ProjectionAnalyzer.ReasonDuplicate;
    private const string TypedReason = "ann.typed";
    private const string ErrorOfPrefix = "cdErrorOf";
    private const string CodeOfPrefix = "cdCodeOf";
    private const int MinimumFlagBits = 8;

    private readonly ProjectionAnalysis _analysis;
    private readonly ZigRawLayer _raw;
    private readonly Module _module;
    private readonly string _rawFile;
    private readonly bool _isPublic;
    private readonly HashSet<string> _topNames = new(StringComparer.Ordinal) { RawImport, StdImport };
    private readonly HashSet<string> _flagsEnums = new(StringComparer.Ordinal);
    private readonly List<(string Name, string Text)> _types = [];
    private readonly List<(string Key, string Text)> _constants = [];
    private readonly List<(string Key, string Text)> _functions = [];
    private readonly SortedDictionary<string, string> _helpers = new(StringComparer.Ordinal);
    private readonly HashSet<string> _refused = new(StringComparer.Ordinal);
    private readonly List<Refusal> _refusals = [];

    public ZigEmitter(ProjectionAnalysis analysis, ZigRawLayer raw, string rawFile, bool isPublic)
    {
        _analysis = analysis;
        _raw = raw;
        _module = analysis.Module;
        _rawFile = rawFile;
        _isPublic = isPublic;
    }

    public ZigProjectionOutput Run()
    {
        _refusals.AddRange(_analysis.Refusals);
        RefuseOmitted();
        RefuseUnplaced();
        CollectFlags();
        ReserveTypeNames();
        ReserveFunctionNames();
        foreach (string key in _analysis.Enums)
        {
            if (IsEmittedEnum(key))
            {
                EmitEnum(key);
            }
        }

        foreach (StatusType status in _analysis.StatusTypes)
        {
            EmitStatus(status);
        }

        for (int i = 0; i < _analysis.Owners.Count; i++)
        {
            if (!_analysis.Options.Skip.Contains(_analysis.Owners[i].Key))
            {
                EmitOwner(i);
            }
        }

        foreach (TableShape table in _analysis.Tables)
        {
            EmitTable(table);
        }

        foreach (StructShape shape in _analysis.Structs)
        {
            EmitStruct(shape);
        }

        EmitFunctions();
        return new ZigProjectionOutput(Source(), RefusalText());
    }

    private void Refuse(string key, string reason)
    {
        if (_refused.Add(key))
        {
            _refusals.Add(new Refusal(key, reason));
        }
    }

    private static bool IsUnplaced(FunctionShape shape)
    {
        if (!shape.Params.Exists(item => item.TypedOut))
        {
            return false;
        }

        bool alone = shape.Params.Count(item => item.Role == ParamRole.Out) == 1;
        bool returned = shape.Return == ReturnRole.Void || shape.Return == ReturnRole.Status && shape.Successes.Count == 1 && !shape.StatusNonNegative && shape.EnumerateCount < 0;
        return !(alone && returned);
    }

    private static bool IsUnformed(FunctionShape shape) =>
        shape.Params.Exists(item => item.Role == ParamRole.Callback && item.CallbackParams!.Exists(IsUnformed));

    private static bool IsUnformed(CallbackParamShape parameter) =>
        IsTableSequence(parameter);

    private static bool IsTableSequence(CallbackParamShape parameter) =>
        parameter.Role == CallbackParamRole.Sequence && parameter.Table >= 0;

    private static string ReasonOf(FunctionShape shape) =>
        IsUnplaced(shape) ? TypedReason
        : shape.Params.Exists(item => item.Role == ParamRole.Callback && item.CallbackParams!.Exists(IsTableSequence)) ? ProjectionAnalyzer.ReasonSequence
        : ProjectionAnalyzer.ReasonRawPointer;

    private void RefuseUnplaced()
    {
        _analysis.LeaveCallbackSlotsUnanswered(TakesCallbackType);
        foreach (FunctionShape shape in _analysis.Functions.Where(item => item.IsProjected && (IsUnplaced(item) || IsUnformed(item))))
        {
            Refuse(shape.Key, ReasonOf(shape));
        }

        foreach ((string key, SlotShape slot) in _analysis.Tables.SelectMany(table => table.Slots.Select(slot => (table.Key, slot)))
            .Concat(_analysis.StructMethods.SelectMany(set => set.Methods.Select(slot => (set.Key, slot)))))
        {
            if (IsUnplaced(slot.Shape) || IsUnformed(slot.Shape))
            {
                Refuse(key + "." + slot.Field, ReasonOf(slot.Shape));
            }
        }
    }

    private void RefuseOmitted()
    {
        foreach (Refusal refusal in _refusals)
        {
            _refused.Add(refusal.Key);
        }

        for (int i = 0; i < _analysis.Functions.Count; i++)
        {
            FunctionShape shape = _analysis.Functions[i];
            if (_raw.OmittedFunctions.Contains(shape.Key))
            {
                Refuse(shape.Key, ProjectionAnalyzer.ReasonLayout);
                shape.Refusal = ProjectionAnalyzer.ReasonLayout;
                _analysis.Functions[i] = shape;
            }
        }
    }

    private void CollectFlags()
    {
        foreach (FunctionShape shape in _analysis.Functions)
        {
            if (shape.ReturnEnumFlags)
            {
                _flagsEnums.Add(shape.ReturnEnumKey);
            }

            foreach (ParamShape item in shape.Params)
            {
                if (item.EnumFlags)
                {
                    _flagsEnums.Add(item.EnumKey);
                }
            }
        }

        foreach (string key in _analysis.Enums)
        {
            if (new AnnotationSet(_module, _module.Enums[_module.EnumsByKey[key].Index].Attributes).Has("ann.flags"))
            {
                _flagsEnums.Add(key);
            }
        }
    }

    private bool IsEmittedEnum(string key) =>
        !_analysis.Options.Skip.Contains(key) && !_analysis.Options.ExternalEnums.ContainsKey(key) && !_analysis.Options.Unavailable.ContainsKey(key);

    private void ReserveTypeNames()
    {
        foreach (string key in _analysis.Enums.Where(IsEmittedEnum))
        {
            _topNames.Add(ZigNames.Bare(_analysis.TypeName(key)));
        }

        foreach (StatusType status in _analysis.StatusTypes)
        {
            _topNames.Add(ZigNames.Bare(status.Name));
            _topNames.Add(ZigNames.Bare(status.ErrorName));
        }

        for (int i = 0; i < _analysis.Owners.Count; i++)
        {
            if (!_analysis.Owners[i].ValueOwner)
            {
                _topNames.Add(ZigNames.Bare(_analysis.OwnerName(i)));
            }
        }

        foreach (TableShape table in _analysis.Tables)
        {
            _topNames.Add(ZigNames.Bare(table.Name));
        }

        foreach (StructShape shape in _analysis.Structs)
        {
            _topNames.Add(ZigNames.Bare(shape.Name));
        }
    }

    private IEnumerable<OwnerInfo> ValueOwners() => _analysis.Owners.Where(item => item.ValueOwner && !_analysis.Options.Skip.Contains(item.Key));

    private void ReserveFunctionNames()
    {
        var claims = new List<(string Key, List<string> Names)>();
        foreach (ProjectionConstant constant in _analysis.Constants)
        {
            if (!_analysis.Options.Skip.Contains(constant.Name))
            {
                claims.Add((constant.Name, [ZigNames.Bare(_analysis.ConstantName(constant.Name))]));
            }
        }

        foreach (FunctionShape shape in _analysis.Functions)
        {
            if (shape.IsProjected && !shape.Release && shape.Receiver < 0)
            {
                claims.Add((shape.Key, NamesOf(shape)));
            }
        }

        foreach ((string key, List<string> names) in claims.OrderBy(claim => claim.Key, StringComparer.Ordinal))
        {
            if (names.Exists(_topNames.Contains))
            {
                Refuse(key, DuplicateReason);
            }
            else
            {
                _topNames.UnionWith(names);
            }
        }

        var owners = ValueOwners().ToList();
        if (owners.Count > 0 && !_topNames.Add(DeinitName))
        {
            owners.ForEach(owner => Refuse(owner.Key, DuplicateReason));
        }
    }

    private List<string> NamesOf(FunctionShape shape)
    {
        string name = ZigNames.Bare(_analysis.FunctionName(shape.Key));
        return shape.EnumerateCount >= 0 ? [name + "Count", name] : [name];
    }

    private string Source()
    {
        var body = new StringBuilder();
        if (_constants.Count > 0)
        {
            body.Append('\n');
            foreach ((string _, string text) in _constants.OrderBy(item => item.Key, StringComparer.Ordinal))
            {
                body.Append(text).Append('\n');
            }
        }

        foreach ((string _, string text) in _types.OrderBy(item => item.Name, StringComparer.Ordinal))
        {
            body.Append('\n').Append(text);
        }

        foreach ((string _, string text) in _functions.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            body.Append('\n').Append(text);
        }

        foreach (string text in _helpers.Values)
        {
            body.Append('\n').Append(text);
        }

        var source = new StringBuilder(ZigRawLayer.Header);
        source.Append('\n');
        if (body.ToString().Contains(StdImport + ".", StringComparison.Ordinal))
        {
            source.Append("const std = @import(\"std\");\n");
        }

        source.Append(_isPublic ? "pub " : string.Empty).Append("const raw = @import(").Append(ZigLiterals.Text(_rawFile)).Append(");\n");
        return source.Append(body).ToString();
    }

    private string RefusalText()
    {
        var text = new StringBuilder();
        foreach (Refusal refusal in _refusals.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            text.Append("skip ").Append(refusal.Key).Append(": ").Append(refusal.Reason).Append('\n');
        }

        foreach (Refusal refusal in _unimplemented.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            text.Append("no implementation ").Append(refusal.Key).Append(": ").Append(refusal.Reason).Append('\n');
        }

        return text.ToString();
    }

    private List<string> DocLines(string key)
    {
        IdRange attributes;
        if (_module.FunctionsByKey.TryGetValue(key, out FunctionId function))
        {
            attributes = _module.Functions[function.Index].Attributes;
        }
        else if (_module.StructsByKey.TryGetValue(key, out StructId structure))
        {
            attributes = _module.Structs[structure.Index].Attributes;
        }
        else if (_module.EnumsByKey.TryGetValue(key, out EnumId enumeration))
        {
            attributes = _module.Enums[enumeration.Index].Attributes;
        }
        else
        {
            return [];
        }

        return ModuleBuilder.DocOf(_module, attributes) is { } doc
            ? [.. doc.Split('\n').Select(line => ("/// " + line).TrimEnd())]
            : [];
    }

    private static string Block(IEnumerable<string> lines, int depth)
    {
        var text = new StringBuilder();
        string indent = string.Concat(Enumerable.Repeat(Indent, depth));
        foreach (string line in lines)
        {
            text.Append(line.Length == 0 ? string.Empty : indent + line).Append('\n');
        }

        return text.ToString();
    }

    private static List<string> Function(string header, IEnumerable<string> body)
    {
        var lines = new List<string> { header + " {" };
        lines.AddRange(body.Select(line => line.Length == 0 ? line : Indent + line));
        lines.Add("}");
        return lines;
    }

    private string EnumName(string key) =>
        _analysis.Options.ExternalEnums.TryGetValue(key, out string? external) ? external
        : _analysis.Enums.Contains(key) && IsEmittedEnum(key) ? ZigNames.Of(_analysis.TypeName(key))
        : RawPrefix + _raw.TypeName(key);

    private bool IsProjectedEnum(string key) =>
        _analysis.Options.ExternalEnums.ContainsKey(key) || (_analysis.Enums.Contains(key) && IsEmittedEnum(key));

    private string StructTypeName(string key) =>
        _analysis.Options.Types.TryGetValue(key, out ProjectedType named) ? named.Type
        : _analysis.StructOf(key) is var projected and >= 0 ? ZigNames.Of(_analysis.Structs[projected].Name)
        : RawPrefix + _raw.TypeName(key);

    private TypeNode Node(TypeId type) => _module.Types[type.Index];

    private TypeId PointeeOf(TypeId pointer) => new(Node(pointer).A);

    private string Raw(TypeId type) => _raw.Spell(type, RawPrefix);

    private string Projected(TypeId type)
    {
        TypeNode node = Node(type);
        switch (node.Kind)
        {
            case TypeKind.Enum:
                string enumeration = _module.Text(_module.Enums[node.A].Key);
                return IsProjectedEnum(enumeration) ? EnumName(enumeration) : Raw(type);
            case TypeKind.Struct:
                return StructTypeName(_module.Text(_module.Structs[node.A].Key));
            case TypeKind.Array:
                return "[" + node.B.ToString(CultureInfo.InvariantCulture) + "]" + Projected(new TypeId(node.A));
            default:
                return Raw(type);
        }
    }

    private bool IsStructType(TypeId type) => Node(type).Kind == TypeKind.Struct && Projected(type) != Raw(type);

    private const string TextPointer = "[*:0]const u8";

    private string ElementOf(TypeId pointer)
    {
        TypeId element = PointeeOf(pointer);
        if (_analysis.ElementHandleOf(element) is var handle and >= 0)
        {
            return OwnerName(handle);
        }

        return Node(element).Kind == TypeKind.Void ? "u8" : Projected(element);
    }

    private TypeKind KindOf(TypeId type)
    {
        TypeNode node = Node(type);
        return node.Kind == TypeKind.Enum ? Node(_module.Enums[node.A].Underlying).Kind : node.Kind;
    }

    private TypeKind EnumKind(string key) => Node(_module.Enums[_module.EnumsByKey[key].Index].Underlying).Kind;

    private static string Convert(string expression, TypeKind from, TypeKind to)
    {
        if (ZigPrimitives.Name(from) == ZigPrimitives.Name(to))
        {
            return expression;
        }

        bool reinterpret = ZigPrimitives.Bits(from) == ZigPrimitives.Bits(to) && ZigPrimitives.Bits(from) > 0;
        return "@as(" + ZigPrimitives.Name(to) + ", " + (reinterpret ? "@bitCast(" : "@intCast(") + expression + "))";
    }

    private int FlagBits(string key) => Math.Max(MinimumFlagBits, ZigPrimitives.Bits(EnumKind(key)));

    private string ToRawScalar(string expression, TypeId rawType, string enumKey, bool flags)
    {
        TypeKind target = KindOf(rawType);
        if (flags)
        {
            return ZigPrimitives.Bits(target) == FlagBits(enumKey)
                ? "@bitCast(" + expression + ")"
                : "@intCast(@as(u" + FlagBits(enumKey).ToString(CultureInfo.InvariantCulture) + ", @bitCast(" + expression + ")))";
        }

        return Convert("@intFromEnum(" + expression + ")", EnumKind(enumKey), target);
    }

    private string FromRawScalar(string expression, TypeId rawType, string enumKey)
    {
        TypeKind source = KindOf(rawType);
        if (_flagsEnums.Contains(enumKey))
        {
            return ZigPrimitives.Bits(source) == FlagBits(enumKey)
                ? "@bitCast(" + expression + ")"
                : "@bitCast(@as(u" + FlagBits(enumKey).ToString(CultureInfo.InvariantCulture) + ", @intCast(" + expression + ")))";
        }

        return "@enumFromInt(" + Convert(expression, source, EnumKind(enumKey)) + ")";
    }

    private string ProjectedEnumOf(TypeId type) =>
        Node(type) is { Kind: TypeKind.Enum } node && IsProjectedEnum(_module.Text(_module.Enums[node.A].Key)) ? _module.Text(_module.Enums[node.A].Key) : string.Empty;

    private string Unique(string name, HashSet<string> scope)
    {
        string bare = ZigNames.Bare(name);
        while (_topNames.Contains(bare) || scope.Contains(bare))
        {
            bare += "_";
        }

        scope.Add(bare);
        return ZigNames.Of(bare);
    }

    private void Helper(string name, List<string> lines) => _helpers[name] = Block(lines, 0);

    private static string Number(Int128 value) => value.ToString(CultureInfo.InvariantCulture);
}
