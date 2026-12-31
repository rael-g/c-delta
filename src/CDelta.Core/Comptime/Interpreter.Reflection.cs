using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Core.Comptime;

internal sealed partial class Interpreter
{
    private const int KindSize = 4;
    private const int PassingSize = 4;
    private const string PassingMember = "Passing";
    private const string NameMember = "Name";
    private const string OffsetMember = "Offset";
    private const string TypeMember = "Type";
    private const string ValueMember = "Value";
    private const string ArgumentsMember = "Arguments";
    private const string NamedArgumentsMember = "NamedArguments";
    private const string AttributesMember = "Attributes";
    private const string ArgumentConstantMember = "constant";
    private const string IsStaticMember = "IsStatic";
    private const string VisibilityMember = "Visibility";
    private const string ReturnsRefMember = "ReturnsRef";
    private const string HasGetterMember = "HasGetter";
    private const string HasSetterMember = "HasSetter";
    private const int VisibilitySize = 4;
    private const string ReturnTypeMember = "ReturnType";
    private const string ParametersMember = "Parameters";
    private const string IsComptimeMember = "IsComptime";
    private const string DeclaringMember = "declaring";
    private const string IndexMember = "index";
    private const string OptionalValueField = "Value";
    private const string OptionalPresenceField = "HasValue";
    private const string UnionTagField = "Tag";
    private const string InvokeName = "Invoke";
    private const string InvokeParameterPrefix = "arg";
    private const int UnboundIndex = int.MinValue;
    private const string UnboundMethod = "the method cannot be bound to a delegate";
    private const string NoSuchMember = "the type has no such member";
    private const string NotImplemented = "the type does not implement this interface";

    private enum ReflectedPassing
    {
        Value,
        Ref,
        In,
        Out,
    }

    private enum ReflectedKind
    {
        Bool,
        Int,
        Float,
        Pointer,
        Span,
        Array,
        Struct,
        Enum,
        Union,
        Optional,
        Result,
        Delegate,
        FunctionPointer,
        Interface,
        Void,
        Unknown,
    }

    private Value TypeInfoMember(string name, TypeId type, TypeId result, SourceSpan span)
    {
        TypeNode node = _module.Types[type.Index];
        TypeId held = type;
        if (node.Kind == TypeKind.Dyn)
        {
            type = new TypeId(node.A);
            node = _module.Types[type.Index];
        }

        if (node.Kind == TypeKind.Unknown && name is not (IrTyper.TypeInfoKindIntrinsic or IrTyper.TypeInfoNameIntrinsic))
        {
            throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span);
        }

        switch (name)
        {
            case IrTyper.TypeInfoNamespaceIntrinsic:
                return ByteSlice(System.Text.Encoding.UTF8.GetBytes(NamespaceOf(node)));
            case IrTyper.TypeInfoDeclaringIntrinsic:
                return DeclaringOf(node, result);
            case IrTyper.TypeInfoPartialIntrinsic:
                return Scalars.Encode(IsPartial(node) ? 1 : 0, 1);
            case IrTyper.TypeInfoLocationIntrinsic:
                return Location(result, SpanOfType(node));
            case IrTyper.TypeInfoFieldsIntrinsic:
                return Described(result, FieldsOf(type));
            case IrTyper.TypeInfoPropertiesIntrinsic:
                return Described(result, PropertyItems(result, _host.PropertiesOf(type)));
            case IrTyper.TypeInfoMembersIntrinsic:
                return Described(result, MembersOf(type, result));
            case IrTyper.TypeInfoMethodsIntrinsic:
                return Described(result, MethodsOf(type, result));
            case IrTyper.TypeInfoGenericMethodsIntrinsic:
                return Described(result, MethodItems(type, result, _host.GenericMethodsOf(type).Select(method => (UnboundIndex, method))));
            case IrTyper.TypeInfoConstructorsIntrinsic:
                return Described(result, MethodItems(type, result, ConstructorsOf(node).Select(method => (UnboundIndex, method))));
            case IrTyper.TypeInfoInvokeIntrinsic:
                return InvokeOf(type, node, result, span);
            case IrTyper.TypeInfoInterfacesIntrinsic:
                return Handles(result, _host.InterfacesOf(type));
            case IrTyper.TypeInfoAttributesIntrinsic:
                return Attributed(result, AttributesOfType(node));
            case IrTyper.TypeInfoTypeArgumentsIntrinsic:
                return Handles(result, TypeArgumentsOf(node, span));
            case IrTyper.TypeInfoKindIntrinsic:
                return Scalars.Encode((int)(TryArray(type, out _, out _) ? ReflectedKind.Array : KindOf(node.Kind, span)), KindSize);
            case IrTyper.TypeInfoNameIntrinsic:
                return ByteSlice(System.Text.Encoding.UTF8.GetBytes(NameOf(node, span)));
            case IrTyper.TypeInfoFlagsIntrinsic:
                return Scalars.Encode(IsFlags(node) ? 1 : 0, 1);
            case IrTyper.TypeInfoLengthIntrinsic:
                return Scalars.Encode(TryArray(type, out _, out int length) ? length : 0, SliceLengthSize);
            case IrTyper.TypeInfoSizeIntrinsic or IrTyper.TypeInfoAlignmentIntrinsic when node.Kind == TypeKind.Opaque:
                throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span);
            case IrTyper.TypeInfoSizeIntrinsic:
                return Scalars.Encode(SizeOf(held), SliceLengthSize);
            case IrTyper.TypeInfoAlignmentIntrinsic:
                return Scalars.Encode(AlignOf(held), SliceLengthSize);
            case IrTyper.TypeInfoSignedIntrinsic:
                TypeKind scalar = IrTypes.ScalarKind(_module, type);
                return Scalars.Encode(IrTypes.IsInteger(scalar) && IrTypes.IsSigned(scalar, _target) ? 1 : 0, 1);
            default:
                if (TryArray(type, out TypeId element, out _))
                {
                    return DescribedHandle(element.Index);
                }

                return node.Kind is TypeKind.Ptr or TypeKind.Slice or TypeKind.Optional
                    ? DescribedHandle(node.A)
                    : throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span);
        }
    }

    private List<Dictionary<string, Value>> FieldsOf(TypeId type)
    {
        TypeNode node = _module.Types[type.Index];
        var items = new List<Dictionary<string, Value>>();
        if (node.Kind == TypeKind.Optional)
        {
            var value = new TypeId(node.A);
            items.Add(LaidOutField(OptionalValueField, 0, value));
            items.Add(LaidOutField(OptionalPresenceField, SizeOf(value), new ModuleBuilder(_module).Primitive(TypeKind.Bool)));
            return items;
        }

        if (node.Kind == TypeKind.Union)
        {
            _layouts.OfUnion(new UnionId(node.A));
            UnionDecl union = _module.Unions[node.A];
            int payload = PayloadOffset(type, SourceSpan.None);
            items.Add(LaidOutField(UnionTagField, 0, union.Tag));
            items.AddRange(UnionMembers(union).Select(member => LaidOutField(MemberName(member), payload, member)));
            return items;
        }

        if (node.Kind != TypeKind.Struct || TryArray(type, out _, out _))
        {
            return items;
        }

        _layouts.OfStruct(new StructId(node.A));
        StructDecl declaration = _module.Structs[node.A];
        IReadOnlyList<int> visibility = _host.FieldVisibilityOf(new StructId(node.A));
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = _module.Fields[declaration.Fields.Start + i];
            items.Add(new Dictionary<string, Value>
            {
                [AttributesMember] = Attributed(SliceOfReflected(IrTyper.AttributeInfoKey), field.Attributes),
                [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(_module.Text(field.Name))),
                [LocationMember] = Location(SourceLocationType(), field.Span),
                [OffsetMember] = Scalars.Encode(field.Offset, SliceLengthSize),
                [TypeMember] = DescribedHandle(IrSubstitution.FieldType(_module, node, i).Index),
                [VisibilityMember] = VisibilityValue(i < visibility.Count ? (MemberVisibility)visibility[i] : MemberVisibility.Public),
            });
        }

        if (FlexibleMemberOf(declaration) is { } flexible)
        {
            FieldDecl? last = declaration.Fields.Count > 0 ? _module.Fields[declaration.Fields.Start + declaration.Fields.Count - 1] : null;
            int end = last is { } field ? field.Offset + SizeOf(field.Type) : 0;
            int alignment = declaration.Layout == StructLayoutKind.Packed ? 1 : AlignOf(flexible.Element);
            items.Add(LaidOutField(flexible.Name, (end + alignment - 1) / alignment * alignment, new ModuleBuilder(_module).ArrayOf(flexible.Element, 0)));
        }

        return items;
    }

    private (string Name, TypeId Element)? FlexibleMemberOf(StructDecl declaration)
    {
        for (int i = 0; i < declaration.Attributes.Count; i++)
        {
            AttributeNode attribute = _module.Attributes[declaration.Attributes.Start + i];
            if (_module.Text(attribute.Name) == IrTypes.FlexibleAttribute)
            {
                ConstNode name = _module.Constants[_module.AttributeArgs[attribute.Args.Start].Value.Index];
                ConstNode element = _module.Constants[_module.AttributeArgs[attribute.Args.Start + 1].Value.Index];
                return (System.Text.Encoding.UTF8.GetString(_module.Bytes[name.Bytes.Index]), new TypeId((int)element.Value));
            }
        }

        return null;
    }

    private Dictionary<string, Value> LaidOutField(string name, int offset, TypeId type) => new()
    {
        [AttributesMember] = Attributed(SliceOfReflected(IrTyper.AttributeInfoKey), IdRange.Empty),
        [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(name)),
        [LocationMember] = Location(SourceLocationType(), null),
        [OffsetMember] = Scalars.Encode(offset, SliceLengthSize),
        [TypeMember] = DescribedHandle(type.Index),
        [VisibilityMember] = VisibilityValue(MemberVisibility.Public),
    };

    private static Value VisibilityValue(MemberVisibility visibility) => Scalars.Encode((int)visibility, VisibilitySize);

    private List<Dictionary<string, Value>> PropertyItems(TypeId slice, IReadOnlyList<ReflectedProperty> properties)
    {
        StructDecl info = _module.Structs[_module.Types[_module.Types[slice.Index].A].A];
        return
        [
            .. properties.Select(property => new Dictionary<string, Value>
            {
                [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(property.Declared.Name)),
                [LocationMember] = Location(SourceLocationType(), property.Declared.Span),
                [VisibilityMember] = VisibilityValue(property.Declared.Visibility),
                [IsStaticMember] = Scalars.Encode(property.Declared.IsStatic ? 1 : 0, 1),
                [TypeMember] = DescribedHandle(property.Declared.Return.Index),
                [ReturnsRefMember] = Scalars.Encode(property.Declared.ReturnsRef ? 1 : 0, 1),
                [HasGetterMember] = Scalars.Encode(property.HasGetter ? 1 : 0, 1),
                [HasSetterMember] = Scalars.Encode(property.HasSetter ? 1 : 0, 1),
                [AttributesMember] = Attributed(FieldType(info, AttributesMember), property.Declared.Attributes),
            }),
        ];
    }

    private IEnumerable<TypeId> UnionMembers(UnionDecl union) =>
        Enumerable.Range(union.Members.Start, union.Members.Count).Select(index => _module.UnionMembers[index]);

    private string MemberName(TypeId member) => SimpleName(_module.Text(_module.Structs[_module.Types[member.Index].A].Name));

    private bool TryArray(TypeId type, out TypeId element, out int length)
    {
        TypeNode node = _module.Types[type.Index];
        bool array = node.Kind == TypeKind.Array;
        element = array ? new TypeId(node.A) : TypeId.None;
        length = array ? node.B : 0;
        return array;
    }

    private bool IsFlags(TypeNode node)
    {
        if (node.Kind != TypeKind.Enum)
        {
            return false;
        }

        IdRange attributes = _module.Enums[node.A].Attributes;
        return Enumerable.Range(attributes.Start, attributes.Count).Any(index => _module.Text(_module.Attributes[index].Name) == IrTypes.FlagsAttribute);
    }

    private IReadOnlyList<ReflectedMethod> ConstructorsOf(TypeNode node) =>
        node.Kind == TypeKind.Struct ? _host.ConstructorsOf(new StructId(node.A)) : [];

    private List<Dictionary<string, Value>> MethodsOf(TypeId type, TypeId slice)
    {
        TypeNode node = _module.Types[type.Index];
        if (node.Kind == TypeKind.Dyn)
        {
            node = _module.Types[node.A];
        }

        return node.Kind switch
        {
            TypeKind.Struct => MethodItems(type, slice, _host.MethodsOf(new StructId(node.A)).Select((method, index) => (index, method))),
            TypeKind.Interface => MethodItems(type, slice, _host.InterfaceMethodsOf(new InterfaceId(node.A)).Select(method => (UnboundIndex, method))),
            _ => [],
        };
    }

    private Value InvokeOf(TypeId type, TypeNode node, TypeId result, SourceSpan span)
    {
        if (node.Kind is not (TypeKind.Closure or TypeKind.Fn))
        {
            throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span);
        }

        SigNode sig = _module.Sigs[node.A];
        var parameters = new List<ReflectedParameter>();
        int position = 0;
        foreach (int encoded in _module.TypeLists[sig.Params.Index])
        {
            var parameter = SigParam.Decode(encoded);
            TypeId declared = parameter.Mode == ParamMode.Value ? parameter.Type : new TypeId(_module.Types[parameter.Type.Index].A);
            parameters.Add(new ReflectedParameter(InvokeParameterPrefix + position++, declared, parameter.Mode, false, IdRange.Empty));
        }

        TypeId returned = sig.ReturnMode == ParamMode.Value ? sig.Return : new TypeId(_module.Types[sig.Return.Index].A);
        var invoke = new ReflectedMethod(InvokeName, false, returned, parameters, IdRange.Empty, SourceSpan.None) { ReturnsRef = sig.ReturnMode != ParamMode.Value };
        return Structure(result, MethodItems(type, SliceOfReflected(IrTyper.MethodInfoKey), [(UnboundIndex, invoke)])[0]);
    }

    private Value ImplementationMember(TypeId type, TypeId contract, TypeId slice, SourceSpan span) =>
        _host.Implementation(type, contract) is { } methods
            ? Described(slice, MethodItems(type, slice, methods))
            : throw new ComptimeError(DiagnosticCode.CD4015, NotImplemented, span);

    private List<Dictionary<string, Value>> MethodItems(TypeId type, TypeId slice, IEnumerable<(int Index, ReflectedMethod Method)> methods)
    {
        StructDecl info = _module.Structs[_module.Types[_module.Types[slice.Index].A].A];
        return
        [
            .. methods.Select(entry => new Dictionary<string, Value>
            {
                [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(entry.Method.Name)),
                [LocationMember] = Location(SourceLocationType(), entry.Method.Span),
                [IsStaticMember] = Scalars.Encode(entry.Method.IsStatic ? 1 : 0, 1),
                [VisibilityMember] = VisibilityValue(entry.Method.Visibility),
                [ReturnsRefMember] = Scalars.Encode(entry.Method.ReturnsRef ? 1 : 0, 1),
                [ReturnTypeMember] = DescribedHandle(entry.Method.Return.Index),
                [ParametersMember] = ParametersOf(FieldType(info, ParametersMember), entry.Method),
                [AttributesMember] = Attributed(FieldType(info, AttributesMember), entry.Method.Attributes),
                [DeclaringMember] = DescribedHandle(type.Index),
                [IndexMember] = Scalars.Encode(entry.Index, SliceLengthSize),
            }),
        ];
    }

    private TypeId FieldType(StructDecl declaration, string name) =>
        Enumerable.Range(declaration.Fields.Start, declaration.Fields.Count)
            .Select(index => _module.Fields[index])
            .First(field => _module.Text(field.Name) == name)
            .Type;

    private Value ParametersOf(TypeId slice, ReflectedMethod method)
    {
        StructDecl info = _module.Structs[_module.Types[_module.Types[slice.Index].A].A];
        return Described(slice,
        [
            .. method.Parameters.Select(parameter => new Dictionary<string, Value>
            {
                [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(parameter.Name)),
                [TypeMember] = DescribedHandle(parameter.Type.Index),
                [PassingMember] = Scalars.Encode((int)PassingOf(parameter.Mode), PassingSize),
                [IsComptimeMember] = Scalars.Encode(parameter.IsComptime ? 1 : 0, 1),
                [AttributesMember] = Attributed(FieldType(info, AttributesMember), parameter.Attributes),
            }),
        ]);
    }

    private static ReflectedPassing PassingOf(ParamMode mode) => mode switch
    {
        ParamMode.Ref => ReflectedPassing.Ref,
        ParamMode.RefReadonly => ReflectedPassing.In,
        ParamMode.Out => ReflectedPassing.Out,
        _ => ReflectedPassing.Value,
    };

    private Value BoundDelegate(Value method, TypeId info, TypeId delegateType, SourceSpan span)
    {
        _layouts.OfStruct(new StructId(_module.Types[info.Index].A));
        StructDecl declaration = _module.Structs[_module.Types[info.Index].A];
        FieldDecl declaring = Named(declaration, DeclaringMember);
        FieldDecl index = Named(declaration, IndexMember);
        var type = new TypeId(_memory.ResolveType(method.Part(declaring.Offset, _target.PointerSize), span));
        int position = (int)Scalars.Decode(method.Part(index.Offset, SliceLengthSize), 0, SliceLengthSize, true);
        if (position == UnboundIndex || _module.Types[type.Index].Kind != TypeKind.Struct)
        {
            throw new ComptimeError(DiagnosticCode.CD4011, UnboundMethod, span);
        }

        FunctionId thunk = _host.Bind(new StructId(_module.Types[type.Index].A), position, delegateType, span);
        return ConstantValue(new ModuleBuilder(_module).FunctionConstant(delegateType, thunk));
    }

    private FieldDecl Named(StructDecl declaration, string name) =>
        Enumerable.Range(declaration.Fields.Start, declaration.Fields.Count)
            .Select(index => _module.Fields[index])
            .First(field => _module.Text(field.Name) == name);

    private List<Dictionary<string, Value>> MembersOf(TypeId type, TypeId slice)
    {
        TypeNode node = _module.Types[type.Index];
        var items = new List<Dictionary<string, Value>>();
        if (node.Kind == TypeKind.Union)
        {
            StructDecl described = _module.Structs[_module.Types[_module.Types[slice.Index].A].A];
            items.AddRange(UnionMembers(_module.Unions[node.A]).Select((member, index) => new Dictionary<string, Value>
            {
                [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(MemberName(member))),
                [ValueMember] = Scalars.Encode(UnionDecl.TagOf(index), sizeof(long)),
                [AttributesMember] = Attributed(FieldType(described, AttributesMember), IdRange.Empty),
            }));
            return items;
        }

        if (node.Kind != TypeKind.Enum)
        {
            return items;
        }

        EnumDecl declaration = _module.Enums[node.A];
        StructDecl info = _module.Structs[_module.Types[_module.Types[slice.Index].A].A];
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            EnumMember member = _module.EnumMembers[declaration.Members.Start + i];
            items.Add(new Dictionary<string, Value>
            {
                [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(_module.Text(member.Name))),
                [ValueMember] = Scalars.Encode((System.Numerics.BigInteger)member.Value, sizeof(long)),
                [AttributesMember] = Attributed(FieldType(info, AttributesMember), member.Attributes),
            });
        }

        return items;
    }

    private string NamespaceOf(TypeNode node)
    {
        StringId? space = node.Kind switch
        {
            TypeKind.Struct => _module.Structs[node.A].Namespace,
            TypeKind.Enum => _module.Enums[node.A].Namespace,
            TypeKind.Union => _module.Unions[node.A].Namespace,
            TypeKind.Interface => _module.Interfaces[node.A].Namespace,
            TypeKind.Opaque => _module.Opaques[node.A].Namespace,
            _ => null,
        };
        return space is { IsNone: false } named ? _module.Text(named) : string.Empty;
    }

    private Value DeclaringOf(TypeNode node, TypeId result)
    {
        TypeId? declaring = node.Kind switch
        {
            TypeKind.Struct => _module.Structs[node.A].Declaring,
            TypeKind.Enum => _module.Enums[node.A].Declaring,
            TypeKind.Union => _module.Unions[node.A].Declaring,
            TypeKind.Interface => _module.Interfaces[node.A].Declaring,
            TypeKind.Opaque => _module.Opaques[node.A].Declaring,
            _ => null,
        };
        var held = Value.Zero(SizeOf(result));
        if (declaring is { IsNone: false } outer)
        {
            held.Put(0, DescribedHandle(outer.Index));
            held.Put(SizeOf(new TypeId(_module.Types[result.Index].A)), Scalars.Encode(OptionalSome, OptionalHasSize));
        }

        return held;
    }

    private bool IsPartial(TypeNode node) => node.Kind switch
    {
        TypeKind.Struct => _module.Structs[node.A].Partial,
        TypeKind.Enum => _module.Enums[node.A].Partial,
        TypeKind.Interface => _module.Interfaces[node.A].Partial,
        _ => false,
    };

    private SourceSpan? SpanOfType(TypeNode node) => node.Kind switch
    {
        TypeKind.Struct => _host.IsConstructed(new StructId(node.A)) ? null : _module.Structs[node.A].Span,
        TypeKind.Enum => _module.Enums[node.A].Span,
        TypeKind.Union => _module.Unions[node.A].Span,
        TypeKind.Interface => _module.Interfaces[node.A].Span,
        TypeKind.Opaque => _module.Opaques[node.A].Span,
        _ => null,
    };

    private IdRange AttributesOfType(TypeNode node) => node.Kind switch
    {
        TypeKind.Struct => _module.Structs[node.A].Attributes,
        TypeKind.Enum => _module.Enums[node.A].Attributes,
        TypeKind.Opaque => _module.Opaques[node.A].Attributes,
        _ => IdRange.Empty,
    };

    private TypeId SourceLocationType() => new ModuleBuilder(_module).StructType(_module.StructsByKey[IrTyper.SourceLocationKey]);

    private TypeId SliceOfReflected(string key) => new ModuleBuilder(_module).SliceOf(new ModuleBuilder(_module).StructType(_module.StructsByKey[key]), true);

    private bool AttributeIs(Body body, Allocation[] frame, Rvalue rvalue, SourceSpan span)
    {
        OperandId subject = body.Args[rvalue.Args.Start];
        var info = new StructId(_module.Types[IrTyper.OfOperand(_module, body, subject).Index].A);
        _layouts.OfStruct(info);
        Value held = Operand(body, frame, subject, span);
        var applied = new TypeId(_memory.ResolveType(held.Part(Named(_module.Structs[info.Index], TypeMember).Offset, _target.PointerSize), span));
        var asked = new TypeId(_memory.ResolveType(Operand(body, frame, body.Args[rvalue.Args.Start + 1], span), span));
        return applied == asked
            || _module.Types[applied.Index].Kind == TypeKind.Struct && _module.Types[asked.Index].Kind == TypeKind.Struct
                && _host.Constructs(new StructId(_module.Types[asked.Index].A), new StructId(_module.Types[applied.Index].A));
    }

    private Value Attributed(TypeId slice, IdRange attributes)
    {
        var items = new List<Dictionary<string, Value>>();
        for (int i = 0; i < attributes.Count; i++)
        {
            AttributeNode attribute = _module.Attributes[attributes.Start + i];
            if (attribute.Type.IsNone)
            {
                continue;
            }

            var element = new TypeId(_module.Types[slice.Index].A);
            StructDecl info = _module.Structs[_module.Types[element.Index].A];
            TypeId arguments = _module.Fields[info.Fields.Start + 1].Type;
            items.Add(new Dictionary<string, Value>
            {
                [TypeMember] = DescribedHandle(attribute.Type.Index),
                [ArgumentsMember] = ArgumentsOf(arguments, attribute, false),
                [NamedArgumentsMember] = ArgumentsOf(arguments, attribute, true),
            });
        }

        return Described(slice, items);
    }

    private Value ArgumentsOf(TypeId slice, AttributeNode attribute, bool named)
    {
        var items = new List<Dictionary<string, Value>>();
        for (int i = 0; i < attribute.Args.Count; i++)
        {
            AttributeArg argument = _module.AttributeArgs[attribute.Args.Start + i];
            if (argument.Name.IsNone == named)
            {
                continue;
            }

            items.Add(ArgumentOf(argument));
        }

        return Described(slice, items);
    }

    private Dictionary<string, Value> ArgumentOf(AttributeArg argument)
    {
        ConstNode constant = _module.Constants[argument.Value.Index];
        TypeNode declared = _module.Types[constant.Type.Index];
        TypeId type = constant.Type;
        Value value;
        if (declared.Kind == TypeKind.ComptimeType)
        {
            type = new ModuleBuilder(_module).Primitive(TypeKind.ComptimeTypeInfo);
            value = DescribedHandle((int)constant.Value);
        }
        else if (declared.Kind == TypeKind.Array)
        {
            type = new ModuleBuilder(_module).SliceOf(new TypeId(declared.A), true);
            value = ArrayArgument(type, argument.Value, declared.B);
        }
        else
        {
            value = ConstantValue(argument.Value);
        }

        Allocation stored = _memory.Allocate(value.Size, AllocationKind.Constant);
        Array.Copy(value.Bytes, stored.Data, value.Size);
        Array.Fill(stored.Defined, true);
        return new Dictionary<string, Value>
        {
            [NameMember] = ByteSlice(System.Text.Encoding.UTF8.GetBytes(argument.Name.IsNone ? string.Empty : _module.Text(argument.Name))),
            [TypeMember] = DescribedHandle(type.Index),
            [ArgumentConstantMember] = _memory.Handle(new Pointer(stored.Id, 0)),
        };
    }

    private Value ArrayArgument(TypeId slice, ConstId array, int length)
    {
        Value elements = ConstantValue(array);
        Allocation data = _memory.Allocate(elements.Size, AllocationKind.Constant);
        Array.Copy(elements.Bytes, data.Data, elements.Size);
        Array.Fill(data.Defined, true);
        var result = Value.Zero(SizeOf(slice));
        result.Put(0, _memory.Handle(new Pointer(data.Id, 0)));
        result.Put(_target.PointerSize, Scalars.Encode(length, SliceLengthSize));
        return result;
    }

    private IReadOnlyList<TypeId> TypeArgumentsOf(TypeNode node, SourceSpan span) => node.Kind switch
    {
        TypeKind.Struct => _host.TypeArgumentsOf(new StructId(node.A)),
        TypeKind.Slice or TypeKind.Optional => [new TypeId(node.A)],
        TypeKind.Interface => _host.InterfaceArgumentsOf(new InterfaceId(node.A)),
        TypeKind.Result or TypeKind.Closure or TypeKind.Dyn or TypeKind.Union =>
            throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span),
        _ => [],
    };

    private Value Handles(TypeId slice, IReadOnlyList<TypeId> types)
    {
        int size = _target.PointerSize;
        Allocation data = _memory.Allocate(size * types.Count, AllocationKind.Constant);
        for (int i = 0; i < types.Count; i++)
        {
            Value handle = DescribedHandle(types[i].Index);
            Array.Copy(handle.Bytes, 0, data.Data, i * size, size);
            Array.Fill(data.Defined, true, i * size, size);
        }

        var result = Value.Zero(SizeOf(slice));
        result.Put(0, _memory.Handle(new Pointer(data.Id, 0)));
        result.Put(size, Scalars.Encode(types.Count, SliceLengthSize));
        return result;
    }

    private Value Described(TypeId slice, List<Dictionary<string, Value>> items)
    {
        var element = new TypeId(_module.Types[slice.Index].A);
        StructId id = new(_module.Types[element.Index].A);
        _layouts.OfStruct(id);
        StructDecl declaration = _module.Structs[id.Index];
        int size = SizeOf(element);
        Allocation data = _memory.Allocate(size * items.Count, AllocationKind.Constant);
        for (int i = 0; i < items.Count; i++)
        {
            for (int j = 0; j < declaration.Fields.Count; j++)
            {
                FieldDecl field = _module.Fields[declaration.Fields.Start + j];
                Value value = items[i][_module.Text(field.Name)];
                Array.Copy(value.Bytes, 0, data.Data, (i * size) + field.Offset, value.Size);
                Array.Fill(data.Defined, true, (i * size) + field.Offset, value.Size);
            }
        }

        var result = Value.Zero(SizeOf(slice));
        result.Put(0, _memory.Handle(new Pointer(data.Id, 0)));
        result.Put(_target.PointerSize, Scalars.Encode(items.Count, SliceLengthSize));
        return result;
    }

    private static ReflectedKind KindOf(TypeKind kind, SourceSpan span) => kind switch
    {
        TypeKind.Bool => ReflectedKind.Bool,
        TypeKind.F16 or TypeKind.F32 or TypeKind.F64 => ReflectedKind.Float,
        TypeKind.Ptr => ReflectedKind.Pointer,
        TypeKind.Slice => ReflectedKind.Span,
        TypeKind.Struct or TypeKind.Opaque => ReflectedKind.Struct,
        TypeKind.Enum => ReflectedKind.Enum,
        TypeKind.Union => ReflectedKind.Union,
        TypeKind.Optional => ReflectedKind.Optional,
        TypeKind.Result => ReflectedKind.Result,
        TypeKind.Closure => ReflectedKind.Delegate,
        TypeKind.Fn => ReflectedKind.FunctionPointer,
        TypeKind.Interface or TypeKind.Dyn => ReflectedKind.Interface,
        TypeKind.Void => ReflectedKind.Void,
        TypeKind.Unknown => ReflectedKind.Unknown,
        _ when IrTypes.IsInteger(kind) => ReflectedKind.Int,
        _ => throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span),
    };

    private string NameOf(TypeNode node, SourceSpan span)
    {
        switch (node.Kind)
        {
            case TypeKind.Struct:
                return SimpleName(_module.Text(_module.Structs[node.A].Name));
            case TypeKind.Enum:
                return SimpleName(_module.Text(_module.Enums[node.A].Name));
            case TypeKind.Union:
                return SimpleName(_module.Text(_module.Unions[node.A].Name));
            case TypeKind.Interface:
                return SimpleName(_module.Text(_module.Interfaces[node.A].Name));
            case TypeKind.Opaque:
                return SimpleName(_module.Text(_module.Opaques[node.A].Name));
            case TypeKind.Unknown:
                return _module.Strings[node.A];
            case TypeKind.Array:
                return string.Empty;
            case TypeKind.Bool:
                return nameof(Boolean);
            case TypeKind.I8:
                return nameof(SByte);
            case TypeKind.I16:
                return nameof(Int16);
            case TypeKind.I32:
                return nameof(Int32);
            case TypeKind.I64:
                return nameof(Int64);
            case TypeKind.I128:
                return nameof(Int128);
            case TypeKind.U8:
                return nameof(Byte);
            case TypeKind.U16:
                return nameof(UInt16);
            case TypeKind.U32:
                return nameof(UInt32);
            case TypeKind.U64:
                return nameof(UInt64);
            case TypeKind.U128:
                return nameof(UInt128);
            case TypeKind.ISize:
                return nameof(IntPtr);
            case TypeKind.USize:
                return nameof(UIntPtr);
            case TypeKind.F16:
                return nameof(Half);
            case TypeKind.F32:
                return nameof(Single);
            case TypeKind.F64:
                return nameof(Double);
            default:
                throw new ComptimeError(DiagnosticCode.CD4010, NoSuchMember, span);
        }
    }

    private static string SimpleName(string name)
    {
        int arguments = name.IndexOfAny(['<', '`']);
        string definition = arguments < 0 ? name : name[..arguments];
        return definition[(definition.LastIndexOf('.') + 1)..];
    }
}
