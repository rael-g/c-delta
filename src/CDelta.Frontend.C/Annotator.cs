using System.Globalization;
using CDelta.Diagnostics;
using CDelta.Ir;

namespace CDelta.Frontend.C;

internal enum SiteKind
{
    Unknown,
    Function,
    Struct,
    Enum,
    Typedef,
}

internal sealed record PendingAnnotation(SiteKind Kind, string Key, string? Member, ParsedAnnotation Annotation, Location Where, bool Manifest, bool Strict, bool Derived = false);

internal sealed record TypedefUse(string Typedef, SiteKind Kind, string Key, string? Member);

internal sealed class PendingAnnotations : List<PendingAnnotation>
{
    public List<TypedefUse> Uses { get; } = [];

    public HashSet<string> Typedefs { get; } = [];
}

internal sealed class Annotator(ModuleBuilder builder, DiagnosticBag diagnostics)
{
    private enum PlaceKind
    {
        Function,
        Parameter,
        Struct,
        Field,
        Enum,
    }

    private readonly record struct Place(PlaceKind Kind, int Index, int Member);

    private sealed record Applied(string Name, List<(string? Name, ConstId Value)> Arguments, bool Manifest);

    private readonly Dictionary<Place, List<Applied>> _applied = [];
    private readonly HashSet<(string, int, int, string)> _reported = [];
    private Dictionary<string, (TypeId Type, Int128 Value)>? _members;

    private Module Module => builder.Module;

    public void Apply(PendingAnnotations pending)
    {
        var derived = new List<PendingAnnotation>();
        var direct = new List<PendingAnnotation>();
        foreach (PendingAnnotation annotation in pending)
        {
            if (IsTypedef(annotation, pending))
            {
                if (annotation.Member is not null)
                {
                    Report(annotation, "no annotation sits on a member of the typedef " + annotation.Key);
                    continue;
                }

                foreach (TypedefUse use in pending.Uses)
                {
                    if (use.Typedef == annotation.Key)
                    {
                        derived.Add(annotation with { Kind = use.Kind, Key = use.Key, Member = use.Member, Derived = true });
                    }
                }
            }
            else
            {
                direct.Add(annotation);
            }
        }

        foreach (PendingAnnotation annotation in derived.Concat(direct.Where(p => !p.Manifest)).Concat(direct.Where(p => p.Manifest)))
        {
            Add(annotation);
        }

        foreach ((Place place, List<Applied> list) in _applied)
        {
            var added = new List<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)>();
            foreach (Applied item in list)
            {
                added.Add((item.Name, TypeId.None, item.Arguments));
            }

            Write(place, added);
        }
    }

    private bool IsTypedef(PendingAnnotation pending, PendingAnnotations all) =>
        pending.Kind == SiteKind.Typedef
        || pending.Kind == SiteKind.Unknown
        && all.Typedefs.Contains(pending.Key)
        && !Module.FunctionsByKey.ContainsKey(pending.Key)
        && !Module.StructsByKey.ContainsKey(pending.Key)
        && !Module.EnumsByKey.ContainsKey(pending.Key);

    private void Add(PendingAnnotation pending)
    {
        if (!Resolve(pending, out Place place, out AnnotationTargets target, out List<string> siblings))
        {
            return;
        }

        ParsedAnnotation parsed = pending.Annotation;
        AnnotationSpec? spec = AnnotationVocabulary.Find(parsed.Name);
        if (spec is null)
        {
            Report(pending, "the annotation " + parsed.Name + " is not in the vocabulary");
            return;
        }

        if ((spec.Targets & target) == 0)
        {
            if (pending.Derived)
            {
                return;
            }

            Report(pending, "the annotation " + parsed.Name + " does not sit on a " + target.ToString().ToLowerInvariant());
            return;
        }

        if (Arguments(pending, spec, siblings) is not { } arguments)
        {
            return;
        }

        if (!_applied.TryGetValue(place, out List<Applied>? list))
        {
            list = [];
            _applied[place] = list;
        }

        list.RemoveAll(item => item.Name == parsed.Name);
        list.Add(new Applied(parsed.Name, arguments, pending.Manifest));
    }

    private bool Resolve(PendingAnnotation pending, out Place place, out AnnotationTargets target, out List<string> siblings)
    {
        place = default;
        target = AnnotationTargets.None;
        siblings = [];
        Module module = Module;
        SiteKind kind = pending.Kind;
        if (kind == SiteKind.Unknown)
        {
            kind = module.FunctionsByKey.ContainsKey(pending.Key) ? SiteKind.Function
                : module.StructsByKey.ContainsKey(pending.Key) ? SiteKind.Struct
                : module.EnumsByKey.ContainsKey(pending.Key) ? SiteKind.Enum
                : SiteKind.Unknown;
        }

        switch (kind)
        {
            case SiteKind.Function when module.FunctionsByKey.TryGetValue(pending.Key, out FunctionId function):
            {
                FunctionDecl declaration = module.Functions[function.Index];
                int found = -1;
                for (int i = 0; i < declaration.Params.Count; i++)
                {
                    string name = module.Text(module.Params[declaration.Params.Start + i].Name);
                    siblings.Add(name);
                    if (name == pending.Member)
                    {
                        found = i;
                    }
                }

                if (pending.Member is not null && found < 0)
                {
                    Report(pending, "the function " + pending.Key + " has no parameter " + pending.Member);
                    return false;
                }

                place = new Place(pending.Member is null ? PlaceKind.Function : PlaceKind.Parameter, function.Index, found);
                target = pending.Member is null ? AnnotationTargets.Function : AnnotationTargets.Parameter;
                return true;
            }

            case SiteKind.Struct when module.StructsByKey.TryGetValue(pending.Key, out StructId id):
            {
                StructDecl declaration = module.Structs[id.Index];
                int found = -1;
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    string name = module.Text(module.Fields[declaration.Fields.Start + i].Name);
                    siblings.Add(name);
                    if (name == pending.Member)
                    {
                        found = i;
                    }
                }

                if (pending.Member is not null && found < 0)
                {
                    Report(pending, "the struct " + pending.Key + " has no field " + pending.Member);
                    return false;
                }

                place = new Place(pending.Member is null ? PlaceKind.Struct : PlaceKind.Field, id.Index, found);
                target = pending.Member is null ? AnnotationTargets.Struct : AnnotationTargets.Field;
                return true;
            }

            case SiteKind.Enum when module.EnumsByKey.TryGetValue(pending.Key, out EnumId enumId):
                if (pending.Member is not null)
                {
                    Report(pending, "no annotation sits on the member " + pending.Member + " of an enum");
                    return false;
                }

                place = new Place(PlaceKind.Enum, enumId.Index, -1);
                target = AnnotationTargets.Enum;
                return true;
            default:
                if (pending.Strict)
                {
                    Report(pending, "no declaration is named " + pending.Key);
                }

                return false;
        }
    }

    private List<(string? Name, ConstId Value)>? Arguments(PendingAnnotation pending, AnnotationSpec spec, List<string> siblings)
    {
        ParsedAnnotation parsed = pending.Annotation;
        var values = new Dictionary<string, string>();
        for (int i = 0; i < parsed.Arguments.Count; i++)
        {
            (string? name, string value) = parsed.Arguments[i];
            if (name is null)
            {
                if (i >= spec.Arguments.Length)
                {
                    Report(pending, "the annotation " + parsed.Name + " takes " + spec.Arguments.Length + " arguments");
                    return null;
                }

                name = spec.Arguments[i].Name;
            }

            if (Array.FindIndex(spec.Arguments, a => a.Name == name) < 0)
            {
                Report(pending, "the annotation " + parsed.Name + " has no argument " + name);
                return null;
            }

            if (!values.TryAdd(name, value))
            {
                Report(pending, "the argument " + name + " of " + parsed.Name + " is given twice");
                return null;
            }
        }

        var result = new List<(string? Name, ConstId Value)>();
        foreach (ArgumentSpec argument in spec.Arguments)
        {
            if (!values.TryGetValue(argument.Name, out string? value))
            {
                if (!argument.Optional)
                {
                    Report(pending, "the annotation " + parsed.Name + " needs the argument " + argument.Name);
                    return null;
                }

                continue;
            }

            ConstId? constant = Constant(pending, argument, value, siblings);
            if (constant is null)
            {
                return null;
            }

            result.Add((argument.Name, constant.Value));
        }

        return result;
    }

    private ConstId? Constant(PendingAnnotation pending, ArgumentSpec argument, string value, List<string> siblings)
    {
        Module module = Module;
        string key = AnnotationText.WithoutCPrefix(value);
        switch (argument.Kind)
        {
            case ArgumentKind.Plain:
                return builder.TextConstant(value);
            case ArgumentKind.Sibling:
                if (!siblings.Contains(value))
                {
                    Report(pending, "the argument " + argument.Name + " names " + value + ", which the declaration lacks");
                    return null;
                }

                return builder.TextConstant(value);
            case ArgumentKind.Word:
                if (Array.IndexOf(argument.Words!, value) < 0)
                {
                    Report(pending, "the argument " + argument.Name + " is one of " + string.Join(", ", argument.Words!));
                    return null;
                }

                return builder.TextConstant(value);
            case ArgumentKind.Integer:
                if (TryInteger(value, out Int128 number))
                {
                    return builder.IntConstant(builder.Primitive(Ir.TypeKind.I64), number);
                }

                Report(pending, "the argument " + argument.Name + " is an integer");
                return null;
            case ArgumentKind.Value:
                if (TryInteger(value, out Int128 literal))
                {
                    return builder.IntConstant(builder.Primitive(Ir.TypeKind.I64), literal);
                }

                if (Members().TryGetValue(key, out (TypeId Type, Int128 Value) member))
                {
                    return builder.IntConstant(member.Type, member.Value);
                }

                Report(pending, "the argument " + argument.Name + " names no enum member");
                return null;
            case ArgumentKind.Function:
                if (module.FunctionsByKey.TryGetValue(key, out FunctionId function))
                {
                    return builder.FunctionConstant(builder.FunctionTypeOf(function), function);
                }

                Report(pending, "the argument " + argument.Name + " names no function");
                return null;
            default:
                if (module.EnumsByKey.TryGetValue(key, out EnumId enumId))
                {
                    return builder.TypeConstant(builder.EnumType(enumId));
                }

                Report(pending, "the argument " + argument.Name + " names no enum");
                return null;
        }
    }

    private static bool TryInteger(string text, out Int128 value)
    {
        bool negative = text.StartsWith('-');
        string digits = text.TrimStart('-', '+');
        bool hex = digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        bool parsed = hex
            ? Int128.TryParse(digits[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value)
            : Int128.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        if (negative)
        {
            value = -value;
        }

        return parsed;
    }

    private Dictionary<string, (TypeId Type, Int128 Value)> Members()
    {
        if (_members is not null)
        {
            return _members;
        }

        _members = [];
        Module module = Module;
        for (int i = 0; i < module.Enums.Count; i++)
        {
            EnumDecl declaration = module.Enums[i];
            for (int j = 0; j < declaration.Members.Count; j++)
            {
                EnumMember member = module.EnumMembers[declaration.Members.Start + j];
                _members.TryAdd(module.Text(member.Name), (declaration.Underlying, member.Value));
            }
        }

        return _members;
    }

    private void Write(Place place, List<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)> added)
    {
        Module module = Module;
        switch (place.Kind)
        {
            case PlaceKind.Function:
                module.Functions[place.Index] = module.Functions[place.Index] with { Attributes = builder.ExtendAttributes(module.Functions[place.Index].Attributes, added) };
                break;
            case PlaceKind.Parameter:
            {
                int slot = module.Functions[place.Index].Params.Start + place.Member;
                module.Params[slot] = module.Params[slot] with { Attributes = builder.ExtendAttributes(module.Params[slot].Attributes, added) };
                break;
            }

            case PlaceKind.Struct:
                module.Structs[place.Index] = module.Structs[place.Index] with { Attributes = builder.ExtendAttributes(module.Structs[place.Index].Attributes, added) };
                break;
            case PlaceKind.Field:
            {
                int slot = module.Structs[place.Index].Fields.Start + place.Member;
                module.Fields[slot] = module.Fields[slot] with { Attributes = builder.ExtendAttributes(module.Fields[slot].Attributes, added) };
                break;
            }

            default:
                module.Enums[place.Index] = module.Enums[place.Index] with { Attributes = builder.ExtendAttributes(module.Enums[place.Index].Attributes, added) };
                break;
        }
    }

    private void Report(PendingAnnotation pending, string text)
    {
        if (_reported.Add((pending.Where.Path, pending.Where.Line, pending.Where.Column, text)))
        {
            diagnostics.Add(DiagnosticCode.CD6017, pending.Where, new Note(null, text));
        }
    }
}
