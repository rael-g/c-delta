using System.Numerics;
using System.Text;
using CDelta.Core.Hooks;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const string PathMember = "Path";
    private const string LineMember = "Line";
    private const string ColumnMember = "Column";
    private const string LocationMember = "Location";
    private const string WithinMember = "Within";
    private const string RoleMember = "Role";
    private const int RoleSize = 4;
    private const string ContentsMember = "Contents";
    private const string TypesMember = "Types";
    private const string InputsMember = "Inputs";
    private const string OutsideHook = "only a compilation hook can do this";
    private const string ReservedPrefix = "CD";
    private const int SeveritySize = 4;
    private const int ErrorSeverity = 2;
    private const string OutsideInput = "index out of bounds";

    private IReadOnlyList<HookInput> _inputs = [];

    public HookOutput? Hook { get; init; }

    public IReadOnlyList<Value> HookArguments(FunctionId hook, IReadOnlyList<TypeId> types, IReadOnlyList<HookInput> inputs)
    {
        _inputs = inputs;
        FunctionDecl declaration = _module.Functions[hook.Index];
        var arguments = new List<Value>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            TypeId type = _module.Params[declaration.Params.Start + i].Type;
            arguments.Add(i == 0 ? Compilation(type, types, inputs) : Value.Zero(SizeOf(type)));
        }

        return arguments;
    }

    private Value Compilation(TypeId type, IReadOnlyList<TypeId> types, IReadOnlyList<HookInput> inputs)
    {
        StructId id = new(_module.Types[type.Index].A);
        _layouts.OfStruct(id);
        StructDecl declaration = _module.Structs[id.Index];
        TypeId inputSlice = FieldType(declaration, InputsMember);
        return Structure(type, new Dictionary<string, Value>
        {
            [TypesMember] = Handles(FieldType(declaration, TypesMember), types),
            [InputsMember] = Described(inputSlice,
            [
                .. inputs.Select(input => new Dictionary<string, Value>
                {
                    [PathMember] = ByteSlice(Encoding.UTF8.GetBytes(input.Path)),
                    [ContentsMember] = ByteSlice(input.Contents),
                }),
            ]),
        });
    }

    private Value Structure(TypeId type, Dictionary<string, Value> members)
    {
        StructId id = new(_module.Types[type.Index].A);
        _layouts.OfStruct(id);
        StructDecl declaration = _module.Structs[id.Index];
        var result = Value.Zero(SizeOf(type));
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + i];
            result.Put(field.Offset, members[_module.Text(field.Name)]);
        }

        return result;
    }

    private Value Location(TypeId type, SourceSpan? span)
    {
        bool placed = span is { IsNone: false };
        string path = placed ? _module.Sources[span!.Value.File.Index].DisplayPath : string.Empty;
        return Structure(type, new Dictionary<string, Value>
        {
            [PathMember] = ByteSlice(Encoding.UTF8.GetBytes(path)),
            [LineMember] = Scalars.Encode(placed ? span!.Value.Line : 0, SliceLengthSize),
            [ColumnMember] = Scalars.Encode(placed ? span!.Value.Column : 0, SliceLengthSize),
        });
    }

    private Value References(Body body, Allocation[] frame, Rvalue rvalue, TypeId result, SourceSpan span)
    {
        HookOutput output = Hook ?? throw new ComptimeError(DiagnosticCode.CD4010, OutsideHook, span);
        output.AskedForReferences = true;
        OperandId subject = body.Args[rvalue.Args.Start];
        TypeId subjectType = IrTyper.OfOperand(_module, body, subject);
        Value value = Operand(body, frame, subject, span);
        IReadOnlyList<Reference> found;
        if (_module.Types[subjectType.Index].Kind == TypeKind.ComptimeTypeInfo)
        {
            found = _host.References(new TypeId(_memory.ResolveType(value, span)));
        }
        else
        {
            _layouts.OfStruct(new StructId(_module.Types[subjectType.Index].A));
            StructDecl method = _module.Structs[_module.Types[subjectType.Index].A];
            var type = new TypeId(_memory.ResolveType(value.Part(Named(method, DeclaringMember).Offset, _target.PointerSize), span));
            int position = (int)Scalars.Decode(value.Part(Named(method, IndexMember).Offset, SliceLengthSize), 0, SliceLengthSize, true);
            found = _host.References(new StructId(_module.Types[type.Index].A), position);
        }

        StructDecl info = _module.Structs[_module.Types[_module.Types[result.Index].A].A];
        TypeId location = FieldType(info, LocationMember);
        return Described(result,
        [
            .. found.Select(reference => new Dictionary<string, Value>
            {
                [WithinMember] = DescribedHandle(reference.Within.Index),
                [LocationMember] = Location(location, reference.Span),
                [RoleMember] = Scalars.Encode((int)reference.Role, RoleSize),
            }),
        ]);
    }

    private Value InputAt(Body body, Allocation[] frame, Rvalue rvalue, TypeId result, SourceSpan span)
    {
        if (Hook is null)
        {
            throw new ComptimeError(DiagnosticCode.CD4010, OutsideHook, span);
        }

        OperandId subject = body.Args[rvalue.Args.Start];
        TypeId subjectType = IrTyper.OfOperand(_module, body, subject);
        Value input = Operand(body, frame, subject, span);
        _layouts.OfStruct(new StructId(_module.Types[subjectType.Index].A));
        FieldDecl path = Named(_module.Structs[_module.Types[subjectType.Index].A], PathMember);
        string item = Encoding.UTF8.GetString(SliceBytes(input.Part(path.Offset, SizeOf(path.Type)), span));
        Value line = Operand(body, frame, body.Args[rvalue.Args.Start + 1], span);
        Value column = Operand(body, frame, body.Args[rvalue.Args.Start + 2], span);
        RequireDefined(line, span);
        RequireDefined(column, span);
        FieldDecl contents = Named(_module.Structs[_module.Types[subjectType.Index].A], ContentsMember);
        byte[] bytes = SliceBytes(input.Part(contents.Offset, SizeOf(contents.Type)), span);
        if (!Within(bytes, (int)Scalars.Decode(line, 0, SliceLengthSize, true), (int)Scalars.Decode(column, 0, SliceLengthSize, true)))
        {
            throw new ComptimeError(DiagnosticCode.CD4007, OutsideInput, span);
        }

        string full = _inputs.FirstOrDefault(known => known.Path == item)?.FullPath ?? string.Empty;
        return Structure(result, new Dictionary<string, Value>
        {
            [PathMember] = ByteSlice(Encoding.UTF8.GetBytes(full)),
            [LineMember] = line,
            [ColumnMember] = column,
        });
    }

    private static bool Within(ReadOnlySpan<byte> contents, int line, int column)
    {
        if (line < 1 || column < 1)
        {
            return false;
        }

        for (int current = 1; current < line; current++)
        {
            int end = contents.IndexOf((byte)'\n');
            if (end < 0)
            {
                return false;
            }

            contents = contents[(end + 1)..];
        }

        int length = contents.IndexOf((byte)'\n');
        if (length < 0)
        {
            length = contents.Length;
        }
        else if (length > 0 && contents[length - 1] == (byte)'\r')
        {
            length--;
        }

        return column - 1 <= length;
    }

    private Value Add(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        HookOutput output = Hook ?? throw new ComptimeError(DiagnosticCode.CD4010, OutsideHook, span);
        string name = Text(body, frame, body.Args[rvalue.Args.Start], span);
        byte[] contents = SliceBytes(Operand(body, frame, body.Args[rvalue.Args.Start + 1], span), span);
        bool valid = name.Length > 0 && name[0] != '.'
            && name.All(letter => char.IsAsciiLetterOrDigit(letter) || letter is '.' or '_' or '-')
            && output.Sources.All(source => source.Name != name);
        if (!valid)
        {
            throw new ComptimeError(DiagnosticCode.CD4018, name, span);
        }

        output.Sources.Add(new HookSource(name, contents));
        return Value.Zero(0);
    }

    private Value Report(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        HookOutput output = Hook ?? throw new ComptimeError(DiagnosticCode.CD4010, OutsideHook, span);
        string id = Text(body, frame, body.Args[rvalue.Args.Start], span);
        if (id.Length == 0 || !char.IsAsciiLetter(id[0]) || !id.All(char.IsAsciiLetterOrDigit) || id.StartsWith(ReservedPrefix, StringComparison.Ordinal))
        {
            throw new ComptimeError(DiagnosticCode.CD4016, id, span);
        }

        Value severity = Operand(body, frame, body.Args[rvalue.Args.Start + 1], span);
        RequireDefined(severity, span);
        OperandId placed = body.Args[rvalue.Args.Start + 2];
        TypeId locationType = IrTyper.OfOperand(_module, body, placed);
        Value location = Operand(body, frame, placed, span);
        _layouts.OfStruct(new StructId(_module.Types[locationType.Index].A));
        StructDecl declaration = _module.Structs[_module.Types[locationType.Index].A];
        FieldDecl path = Named(declaration, PathMember);
        string file = Encoding.UTF8.GetString(SliceBytes(location.Part(path.Offset, SizeOf(path.Type)), span));
        output.Diagnostics.Add(new HookDiagnostic(
            id,
            (int)Scalars.Decode(severity, 0, SeveritySize, true) == ErrorSeverity,
            file,
            Coordinate(location, Named(declaration, LineMember)),
            Coordinate(location, Named(declaration, ColumnMember)),
            Text(body, frame, body.Args[rvalue.Args.Start + 3], span)));
        return Value.Zero(0);
    }

    /// <summary>The place a location value names, or <c>null</c> for an empty one.</summary>
    internal Location? ErrorTarget(Body body, Allocation[] frame, OperandId operand, SourceSpan span)
    {
        TypeId type = IrTyper.OfOperand(_module, body, operand);
        Value location = Operand(body, frame, operand, span);
        _layouts.OfStruct(new StructId(_module.Types[type.Index].A));
        StructDecl declaration = _module.Structs[_module.Types[type.Index].A];
        FieldDecl path = Named(declaration, PathMember);
        Value held = location.Part(path.Offset, SizeOf(path.Type));
        if (SliceBytes(held, span) is not { Length: > 0 } bytes)
        {
            return null;
        }

        string file = Encoding.UTF8.GetString(bytes);
        return new Location(
            _module.Sources.FirstOrDefault(source => source.DisplayPath == file) is { FullPath: { } full } ? full : file,
            Coordinate(location, Named(declaration, LineMember)),
            Coordinate(location, Named(declaration, ColumnMember)));
    }

    private static int Coordinate(Value location, FieldDecl field) =>
        (int)(BigInteger)Scalars.Decode(location.Part(field.Offset, SliceLengthSize), 0, SliceLengthSize, true);

    private string Text(Body body, Allocation[] frame, OperandId operand, SourceSpan span) =>
        Encoding.UTF8.GetString(SliceBytes(Operand(body, frame, operand, span), span));
}
