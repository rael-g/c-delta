using System.Globalization;
using CDelta.Diagnostics;
using CDelta.Ir;
using ClangSharp.Interop;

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
    private readonly HashSet<(SiteKind Kind, string Key, string File, uint Offset)> _taken = [];

    public HashSet<string> Typedefs { get; } = [];

    public Dictionary<(string Owner, string Member), List<string>> CallbackNames { get; } = [];

    public List<CallbackTypedef> CallbackTypedefs { get; } = [];

    public List<PointeeTypedef> PointeeTypedefs { get; } = [];

    public bool TakeComment(CXCursor cursor, SiteKind kind, string key)
    {
        cursor.CommentRange.Start.GetFileLocation(out CXFile file, out _, out _, out uint offset);
        return _taken.Add((kind, key, file.Name.ToString(), offset));
    }
}

internal sealed record CallbackTypedef(SiteKind Kind, string Owner, string Member, int Parameter, string Typedef);

internal sealed record PointeeTypedef(SiteKind Kind, string Key, string? Slot, int Parameter, string Typedef);

internal sealed class Annotator(ModuleBuilder builder, DiagnosticBag diagnostics, IReadOnlyList<ImportedMacro> macros)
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

    private sealed record Applied(string Name, List<(string? Name, ConstId Value)> Arguments, bool Manifest, bool Derived, Location Where = default);

    internal const char CallbackSeparator = '.';
    internal const string CallbackMark = "cb";
    private const string NullWord = "null";
    private const string TableAnnotation = AnnotationVocabulary.Namespace + "table";
    private const string SlotAnnotation = AnnotationVocabulary.Namespace + "slot";
    private const string ParameterNameSuffix = ".name";
    private const string TableSelf = "self";
    private const string TableContext = "context";
    private const string TableObject = "object";

    private const string DefaultAnnotation = AnnotationVocabulary.Namespace + "default";
    private const string ContextAnnotation = AnnotationVocabulary.Namespace + "context";
    private const string CallbackArgument = "callback";
    private const string OwnedAnnotation = AnnotationVocabulary.Namespace + "owned";
    private const string SequenceAnnotation = AnnotationVocabulary.Namespace + "sequence";
    private const string LastArgument = "last";
    private const string ScopeArgument = "scope";
    private const string ScopeOnce = "once";
    private const string ScopeCopied = "copied";
    private const string SizeArgument = "size";
    private const string LentAnnotation = AnnotationVocabulary.Namespace + "lent";
    private const string UntilArgument = "until";
    private const string CAttributePrefix = "c.";
    private const string AnnotatedMark = "annotated";

    private readonly Dictionary<Place, List<Applied>> _applied = [];
    private readonly List<AnnotationSite> _sites = [];
    private readonly HashSet<(string, int, int, string)> _reported = [];
    private Dictionary<string, (TypeId Type, Int128 Value)>? _members;

    private Dictionary<(string Owner, string Member), List<string>> _callbackNames = [];
    private List<string>? _siblingNames;
    private List<string> _slotNames = [];
    private List<CallbackTypedef> _callbackTypedefs = [];
    private const string OutName = "out";
    private const string InOutName = "inout";

    private Module Module => builder.Module;

    public IReadOnlyList<AnnotationSite> Sites => _sites;

    public void Apply(PendingAnnotations pending)
    {
        _callbackNames = pending.CallbackNames;
        _callbackTypedefs = pending.CallbackTypedefs;
        var derived = new List<PendingAnnotation>();
        var direct = new List<PendingAnnotation>();
        foreach (PendingAnnotation annotation in pending)
        {
            if (IsTypedef(annotation, pending))
            {
                bool callbackParameter = annotation.Member is { Length: > 0 } position && position.All(c => char.IsAsciiDigit(c) || c == CallbackSeparator && !annotation.Manifest);
                if (annotation.Member is not null && !callbackParameter)
                {
                    Report(annotation, "no annotation sits on a member of the typedef " + annotation.Key);
                    continue;
                }

                foreach (TypedefUse use in Uses())
                {
                    if (use.Typedef != annotation.Key)
                    {
                        continue;
                    }

                    if (!callbackParameter)
                    {
                        derived.Add(annotation with { Kind = use.Kind, Key = use.Key, Member = use.Member, Derived = true });
                    }
                    else if (use.Member is not null)
                    {
                        derived.Add(annotation with { Kind = use.Kind, Key = use.Key, Member = use.Member + CallbackSeparator + annotation.Member, Derived = true });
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

        ReachPointees(pending);
        CheckLoans();

        foreach ((Place place, List<Applied> list) in _applied)
        {
            var added = new List<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)>();
            var marks = new List<string>();
            foreach (Applied item in list)
            {
                added.Add((item.Name, TypeId.None, item.Arguments));
                RecordSite(place, item);
                if (!item.Derived)
                {
                    marks.AddRange(AnnotatedCallbacks(place, item.Name).Where(mark => !marks.Contains(mark)).ToList());
                }
            }

            added.AddRange(marks.Select(mark => (mark, TypeId.None, (IReadOnlyList<(string? Name, ConstId Value)>)[])));
            Write(place, added);
        }
    }

    private void ReachPointees(PendingAnnotations pending)
    {
        ILookup<string, PendingAnnotation> typedefs = pending.Where(item => item.Member is null && IsTypedef(item, pending)).ToLookup(item => item.Key);
        foreach (PointeeTypedef use in pending.PointeeTypedefs)
        {
            string position = use.Parameter.ToString(CultureInfo.InvariantCulture);
            string member = use.Slot is null ? position : use.Slot + CallbackSeparator + position;
            foreach (PendingAnnotation annotation in typedefs[use.Typedef].OrderBy(item => item.Manifest))
            {
                PendingAnnotation reached = annotation with { Kind = use.Kind, Key = use.Key, Member = member, Derived = true, Strict = false };
                if (PointsOut(reached))
                {
                    Add(reached);
                }
            }
        }
    }

    private bool PointsOut(PendingAnnotation pending)
    {
        if (!Resolve(pending, out Place place, out _, out _, out string callback) || !_applied.TryGetValue(place, out List<Applied>? list))
        {
            return false;
        }

        string prefix = AnnotationVocabulary.Namespace + callback;
        return list.Exists(item => item.Name == prefix + OutName || item.Name == prefix + InOutName);
    }

    private IEnumerable<TypedefUse> Uses()
    {
        Module module = Module;
        for (int i = 0; i < module.Functions.Count; i++)
        {
            FunctionDecl function = module.Functions[i];
            string key = module.Text(function.Key);
            foreach (string name in Typedefs(function.Attributes, true))
            {
                yield return new TypedefUse(name, SiteKind.Function, key, null);
            }

            for (int j = 0; j < function.Params.Count; j++)
            {
                ParamDecl parameter = module.Params[function.Params.Start + j];
                foreach (string name in Typedefs(parameter.Attributes, false))
                {
                    yield return new TypedefUse(name, SiteKind.Function, key, module.Text(parameter.Name));
                }
            }
        }

        for (int i = 0; i < module.Structs.Count; i++)
        {
            StructDecl declaration = module.Structs[i];
            for (int j = 0; j < declaration.Fields.Count; j++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + j];
                foreach (string name in Typedefs(field.Attributes, false))
                {
                    yield return new TypedefUse(name, SiteKind.Struct, module.Text(declaration.Key), module.Text(field.Name));
                }
            }
        }

        foreach ((SiteKind kind, string owner, string member, int parameter, string name) in _callbackTypedefs)
        {
            if (kind == SiteKind.Function ? module.FunctionsByKey.ContainsKey(owner) : module.StructsByKey.ContainsKey(owner))
            {
                yield return new TypedefUse(name, kind, owner, member + CallbackSeparator + parameter.ToString(CultureInfo.InvariantCulture));
            }
        }
    }

    private IEnumerable<string> Typedefs(IdRange attributes, bool returned)
    {
        Module module = Module;
        for (int i = 0; i < attributes.Count; i++)
        {
            AttributeNode attribute = module.Attributes[attributes.Start + i];
            if (module.Text(attribute.Name) != CHeaderReader.TypedefAttributeName || attribute.Args.Count != 1)
            {
                continue;
            }

            AttributeArg argument = module.AttributeArgs[attribute.Args.Start];
            if (argument.Name.IsNone == returned)
            {
                continue;
            }

            yield return System.Text.Encoding.UTF8.GetString(module.Bytes[module.Constants[argument.Value.Index].Bytes.Index]);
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
        if (!Resolve(pending, out Place place, out AnnotationTargets target, out List<string> siblings, out string callback))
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

        if (parsed.Name == ContextAnnotation && !CheckLastCallback(pending, arguments))
        {
            return;
        }

        if (parsed.Name == TableAnnotation && !ApplyTable(pending, place, arguments))
        {
            return;
        }

        if (!_applied.TryGetValue(place, out List<Applied>? list))
        {
            list = [];
            _applied[place] = list;
        }

        string stored = callback.Length == 0 ? parsed.Name : AnnotationVocabulary.Namespace + callback + parsed.Name[AnnotationVocabulary.Namespace.Length..];
        if (!pending.Derived && list.Exists(item => item.Name == stored && !item.Derived && item.Manifest == pending.Manifest))
        {
            Report(pending, "the annotation " + parsed.Name + " is given twice on one declaration");
            return;
        }

        if (pending.Derived && list.Exists(item => item.Name == stored && !item.Derived))
        {
            return;
        }

        list.RemoveAll(item => item.Name == stored);
        list.Add(new Applied(stored, arguments, pending.Manifest, pending.Derived, pending.Where));
    }

    private bool CheckLastCallback(
        PendingAnnotation pending,
        List<(string? Name, ConstId Value)> arguments)
    {
        List<string> callbacks = Given(arguments, CallbackArgument);
        List<string> last = Given(arguments, LastArgument);
        bool once = Given(arguments, ScopeArgument).Contains(ScopeOnce);
        if (last.Count > 0 && !callbacks.Contains(last[0]))
        {
            string name = pending.Annotation.Name;
            Report(pending, "the argument last of " + name + " names one of its callbacks");
            return false;
        }

        if (last.Count == 0 && once && callbacks.Count > 1)
        {
            string name = pending.Annotation.Name;
            Report(pending, "the annotation " + name + " needs the argument last");
            return false;
        }

        if (Given(arguments, ScopeArgument).Contains(ScopeCopied) != (Given(arguments, SizeArgument).Count > 0))
        {
            Report(pending, "the argument size of " + pending.Annotation.Name + " comes with scope: copied, and only with it");
            return false;
        }

        return true;
    }

    private void CheckLoans()
    {
        foreach ((Place place, List<Applied> list) in _applied)
        {
            if (place.Kind != PlaceKind.Parameter || list.Find(item => item.Name == LentAnnotation) is not { } lent)
            {
                continue;
            }

            FunctionDecl function = Module.Functions[place.Index];
            string until = Given(lent.Arguments, UntilArgument) is [var named, ..] ? named : string.Empty;
            int position = Position(function, until);
            bool ends = position >= 0 && Module.Types[Module.Params[function.Params.Start + position].Type.Index].Kind == Ir.TypeKind.Fn
                && _applied.Any(entry => entry.Key.Kind == PlaceKind.Parameter && entry.Key.Index == place.Index
                    && entry.Value.Exists(item => item.Name == ContextAnnotation && Given(item.Arguments, ScopeArgument).Contains(ScopeOnce)
                        && Given(item.Arguments, CallbackArgument).Exists(callback => Position(function, callback) == position)));
            if (!ends && _reported.Add((lent.Where.Path, lent.Where.Line, lent.Where.Column, LentAnnotation)))
            {
                diagnostics.Add(DiagnosticCode.CD6017, lent.Where, new Note(null, "the argument until of " + LentAnnotation + " names a callback whose context has scope: once"));
            }
        }
    }

    private int Position(FunctionDecl function, string parameter)
    {
        if (int.TryParse(parameter, NumberStyles.None, CultureInfo.InvariantCulture, out int position))
        {
            return position < function.Params.Count ? position : -1;
        }

        for (int i = 0; i < function.Params.Count; i++)
        {
            if (Module.Text(Module.Params[function.Params.Start + i].Name) == parameter)
            {
                return i;
            }
        }

        return -1;
    }

    private List<string> Given(List<(string? Name, ConstId Value)> arguments, string name) =>
        [.. arguments
            .Where(argument => argument.Name == name)
            .Select(argument => Spelled(argument.Value))];

    private string Spelled(ConstId id)
    {
        ConstNode constant = Module.Constants[id.Index];
        return constant.Kind == ConstKind.Bytes
            ? System.Text.Encoding.UTF8.GetString(Module.Bytes[constant.Bytes.Index])
            : constant.Value.ToString(CultureInfo.InvariantCulture);
    }

    private bool ApplyTable(PendingAnnotation pending, Place place, List<(string? Name, ConstId Value)> arguments)
    {
        Module module = Module;
        string[] forms = [TableSelf, TableContext, TableObject];
        var given = arguments.Where(argument => Array.IndexOf(forms, argument.Name) >= 0).ToList();
        if (given.Count != 1)
        {
            Report(pending, "the annotation " + pending.Annotation.Name + " names exactly one of " + string.Join(", ", forms));
            return false;
        }

        string parameter = System.Text.Encoding.UTF8.GetString(module.Bytes[module.Constants[given[0].Value.Index].Bytes.Index]);
        StructDecl declaration = module.Structs[place.Index];
        string owner = module.Text(declaration.Key);
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = module.Fields[declaration.Fields.Start + i];
            TypeNode type = module.Types[field.Type.Index];
            if (type.Kind != Ir.TypeKind.Fn)
            {
                continue;
            }

            int count = module.TypeLists[module.Sigs[type.A].Params.Index].Length;
            _callbackNames.TryGetValue((owner, module.Text(field.Name)), out List<string>? names);
            int index = int.TryParse(parameter, NumberStyles.None, CultureInfo.InvariantCulture, out int position) && position < count
                ? position
                : names?.IndexOf(parameter) ?? Enumerable.Range(0, count).FirstOrDefault(candidate => "p" + candidate == parameter, -1);
            var fieldPlace = new Place(PlaceKind.Field, place.Index, i);
            if (!_applied.TryGetValue(fieldPlace, out List<Applied>? list))
            {
                list = [];
                _applied[fieldPlace] = list;
            }

            list.RemoveAll(item => item.Name == SlotAnnotation);
            list.Add(new Applied(SlotAnnotation, [(given[0].Name, builder.IntConstant(builder.Primitive(Ir.TypeKind.I64), index))], pending.Manifest, pending.Derived));
        }

        return true;
    }

    private bool Resolve(PendingAnnotation pending, out Place place, out AnnotationTargets target, out List<string> siblings, out string callback)
    {
        callback = string.Empty;
        _siblingNames = null;
        _slotNames = [];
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
                string? member = pending.Member;
                string? callbackText = null;
                if (member is not null && member.IndexOf(CallbackSeparator, StringComparison.Ordinal) is var separator and > 0)
                {
                    callbackText = member[(separator + 1)..];
                    member = member[..separator];
                }

                int found = -1;
                for (int i = 0; i < declaration.Params.Count; i++)
                {
                    string name = module.Text(module.Params[declaration.Params.Start + i].Name);
                    siblings.Add(name);
                    if (name == member || IsPosition(member, i))
                    {
                        found = i;
                    }
                }

                if (member is not null && found < 0)
                {
                    if (!pending.Strict)
                    {
                        return false;
                    }

                    Report(pending, "the function " + pending.Key + " has no parameter " + member);
                    return false;
                }

                if (callbackText is not null && !ResolveCallback(pending, pending.Key, member!, module.Params[declaration.Params.Start + found].Type, callbackText, siblings, out callback))
                {
                    return false;
                }

                place = new Place(member is null ? PlaceKind.Function : PlaceKind.Parameter, function.Index, found);
                target = member is null ? AnnotationTargets.Function : AnnotationTargets.Parameter;
                return true;
            }

            case SiteKind.Struct when module.StructsByKey.TryGetValue(pending.Key, out StructId id):
            {
                StructDecl declaration = module.Structs[id.Index];
                string? member = pending.Member;
                string? callbackText = null;
                if (member is not null && member.IndexOf(CallbackSeparator, StringComparison.Ordinal) is var separator and > 0)
                {
                    callbackText = member[(separator + 1)..];
                    member = member[..separator];
                }

                int found = -1;
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    string name = module.Text(module.Fields[declaration.Fields.Start + i].Name);
                    siblings.Add(name);
                    if (name == member)
                    {
                        found = i;
                    }
                }

                if (member is not null && found < 0)
                {
                    Report(pending, "the struct " + pending.Key + " has no field " + member);
                    return false;
                }

                if (member is not null && Module.Types[module.Fields[declaration.Fields.Start + found].Type.Index].Kind == Ir.TypeKind.Fn)
                {
                    _slotNames = [.. siblings];
                }

                if (callbackText is null && member is not null && pending.Annotation.Name == SequenceAnnotation && SlotParameters(pending.Key, member, module.Fields[declaration.Fields.Start + found].Type, siblings))
                {
                    place = new Place(PlaceKind.Field, id.Index, found);
                    target = AnnotationTargets.Field;
                    return true;
                }

                if (callbackText is not null)
                {
                    siblings.Clear();
                    if (!ResolveCallback(pending, pending.Key, member!, module.Fields[declaration.Fields.Start + found].Type, callbackText, siblings, out callback))
                    {
                        return false;
                    }
                }

                place = new Place(member is null ? PlaceKind.Struct : PlaceKind.Field, id.Index, found);
                target = member is null ? AnnotationTargets.Struct : callbackText is null ? AnnotationTargets.Field : AnnotationTargets.Parameter;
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

    private bool ResolveCallback(PendingAnnotation pending, string owner, string member, TypeId type, string text, List<string> siblings, out string callback)
    {
        Module module = Module;
        var path = new System.Text.StringBuilder();
        string scope = member;
        TypeId current = type;
        List<string>? names = null;
        int count = 0;
        foreach (string step in text.Split(CallbackSeparator))
        {
            TypeNode fn = module.Types[current.Index];
            int[] parameters = fn.Kind == Ir.TypeKind.Fn ? module.TypeLists[module.Sigs[fn.A].Params.Index] : [];
            count = parameters.Length;
            _callbackNames.TryGetValue((owner, scope), out names);
            int position = int.TryParse(step, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number : names?.IndexOf(step) ?? -1;
            if (position < 0 || position >= count)
            {
                callback = string.Empty;
                if (pending.Strict)
                {
                    Report(pending, "the parameter " + member + " of " + owner + " is not a function pointer with a parameter " + text);
                }

                return false;
            }

            path.Append(CallbackMark).Append(position.ToString(CultureInfo.InvariantCulture)).Append(CallbackSeparator);
            current = SigParam.Decode(parameters[position]).Type;
            scope += CallbackSeparator + position.ToString(CultureInfo.InvariantCulture);
        }

        callback = path.ToString();
        siblings.Clear();
        _siblingNames = names;
        for (int i = 0; i < count; i++)
        {
            siblings.Add("p" + i.ToString(CultureInfo.InvariantCulture));
        }

        return true;
    }

    private bool SlotParameters(string owner, string member, TypeId type, List<string> siblings)
    {
        TypeNode fn = Module.Types[type.Index];
        if (fn.Kind != Ir.TypeKind.Fn)
        {
            return false;
        }

        siblings.Clear();
        _callbackNames.TryGetValue((owner, member), out _siblingNames);
        int count = Module.TypeLists[Module.Sigs[fn.A].Params.Index].Length;
        for (int i = 0; i < count; i++)
        {
            siblings.Add("p" + i.ToString(CultureInfo.InvariantCulture));
        }

        return true;
    }

    private static bool IsPosition(string? text, int index) =>
        text is not null && text == index.ToString(CultureInfo.InvariantCulture);

    private List<(string? Name, ConstId Value)>? Arguments(PendingAnnotation pending, AnnotationSpec spec, List<string> siblings)
    {
        ParsedAnnotation parsed = pending.Annotation;
        var values = new List<(string Name, string Value)>();
        var words = new List<(string? Name, ConstId Value)>();
        foreach ((string? name, string value) in parsed.Arguments)
        {
            if (name is null && spec.Words is { } accepted && Array.IndexOf(accepted, value) >= 0 && words.Count == 0)
            {
                words.Add((null, builder.TextConstant(value)));
                continue;
            }

            if (name is null)
            {
                Report(pending, "the arguments of " + parsed.Name + " are named");
                return null;
            }

            if (Array.FindIndex(spec.Arguments, a => a.Name == name) < 0)
            {
                Report(pending, "the annotation " + parsed.Name + " has no argument " + name);
                return null;
            }

            bool repeats = parsed.Name == AnnotationVocabulary.Namespace + "status" && name == "success" || parsed.Name == ContextAnnotation && name == CallbackArgument;
            if (!repeats && values.Exists(v => v.Name == name))
            {
                Report(pending, "the argument " + name + " of " + parsed.Name + " is given twice");
                return null;
            }

            values.Add((name, value));
        }

        List<(string? Name, ConstId Value)> result = words;
        foreach (ArgumentSpec argument in spec.Arguments)
        {
            bool given = false;
            foreach ((string name, string value) in values)
            {
                if (name != argument.Name)
                {
                    continue;
                }

                given = true;
                ConstId? constant = Constant(pending, argument, value, siblings);
                if (constant is null)
                {
                    return null;
                }

                result.Add((argument.Name, constant.Value));
            }

            if (!given && !argument.Optional)
            {
                Report(pending, "the annotation " + parsed.Name + " needs the argument " + argument.Name);
                return null;
            }
        }

        return result;
    }

    private bool IsElementCallback(string owner, string path)
    {
        Module module = Module;
        if (path.Split('.') is not [var list, var member] || !module.StructsByKey.TryGetValue(owner, out StructId id))
        {
            return false;
        }

        StructDecl declaration = module.Structs[id.Index];
        for (int i = 0; i < declaration.Fields.Count; i++)
        {
            FieldDecl field = module.Fields[declaration.Fields.Start + i];
            if (module.Text(field.Name) != list)
            {
                continue;
            }

            TypeNode pointer = module.Types[field.Type.Index];
            if (pointer.Kind != Ir.TypeKind.Ptr || module.Types[pointer.A].Kind != Ir.TypeKind.Struct)
            {
                return false;
            }

            StructDecl element = module.Structs[module.Types[pointer.A].A];
            return Enumerable.Range(element.Fields.Start, element.Fields.Count)
                .Any(slot => module.Text(module.Fields[slot].Name) == member && module.Types[module.Fields[slot].Type.Index].Kind == Ir.TypeKind.Fn);
        }

        return false;
    }

    private ConstId? Constant(PendingAnnotation pending, ArgumentSpec argument, string value, List<string> siblings)
    {
        Module module = Module;
        string key = value;
        bool quoted = value.Length >= 2 && value[0] == '"';
        if (quoted && argument.Kind != ArgumentKind.TypeOrPrefix)
        {
            Report(pending, "the argument " + argument.Name + " is not a string");
            return null;
        }

        switch (argument.Kind)
        {
            case ArgumentKind.Plain:
                return builder.TextConstant(value);
            case ArgumentKind.Sibling:
                if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int position) && position < siblings.Count && siblings[position] == "p" + value)
                {
                    return builder.IntConstant(builder.Primitive(Ir.TypeKind.I64), position);
                }

                if (_siblingNames is { } named && named.IndexOf(value) is var namedAt and >= 0 && siblings.Count == named.Count && siblings[namedAt] == "p" + namedAt.ToString(CultureInfo.InvariantCulture))
                {
                    return builder.IntConstant(builder.Primitive(Ir.TypeKind.I64), namedAt);
                }

                if (argument.Name == CallbackArgument && pending.Annotation.Name == ContextAnnotation && IsElementCallback(pending.Key, value))
                {
                    return builder.TextConstant(value);
                }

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
            case ArgumentKind.WordOrMember:
                if (Array.IndexOf(argument.Words!, value) >= 0)
                {
                    return builder.TextConstant(value);
                }

                if (Members().TryGetValue(key, out (TypeId Type, Int128 Value) status))
                {
                    return builder.IntConstant(status.Type, status.Value);
                }

                foreach (ImportedMacro macro in macros)
                {
                    if (macro.Kind == MacroKind.Integer && macro.Name == key)
                    {
                        return builder.IntConstant(builder.Primitive(Ir.TypeKind.I64), macro.Integer);
                    }
                }

                Report(pending, "the argument " + argument.Name + " is a word of the table or a member of the enum");
                return null;
            case ArgumentKind.Integer:
                if (TryInteger(value, out Int128 number))
                {
                    return builder.IntConstant(builder.Primitive(Ir.TypeKind.I64), number);
                }

                Report(pending, "the argument " + argument.Name + " is an integer");
                return null;
            case ArgumentKind.Value:
                if (value == NullWord)
                {
                    return builder.NullConstant(builder.Pointer(builder.Primitive(Ir.TypeKind.Void), TypeFlags.None));
                }

                if (TryInteger(value, out Int128 literal))
                {
                    return builder.IntConstant(builder.Primitive(Ir.TypeKind.I64), literal);
                }

                if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out double floating) && double.IsFinite(floating))
                {
                    return builder.FloatConstant(builder.Primitive(Ir.TypeKind.F64), (ulong)BitConverter.DoubleToInt64Bits(floating));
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

                if (pending.Annotation.Name == OwnedAnnotation && _slotNames.Contains(key))
                {
                    return builder.TextConstant(key);
                }

                Report(pending, "the argument " + argument.Name + " names no function");
                return null;
            case ArgumentKind.TypeOrPrefix:
                if (quoted)
                {
                    return PrefixConstant(pending, argument, value[1..^1]);
                }

                if (module.EnumsByKey.TryGetValue(key, out EnumId statusEnum))
                {
                    return builder.TypeConstant(builder.EnumType(statusEnum));
                }

                Report(pending, "the argument " + argument.Name + " names no enum; a prefix of constants is written in double quotes");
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

    private ConstId? PrefixConstant(PendingAnnotation pending, ArgumentSpec argument, string prefix)
    {
        string? cType = null;
        foreach (ImportedMacro macro in macros)
        {
            if (macro.Kind != MacroKind.Integer || !macro.Name.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }

            if (cType is not null && cType != macro.CType)
            {
                Report(pending, "the constants that start with " + prefix + " have different C types, " + cType + " and " + macro.CType);
                return null;
            }

            cType = macro.CType;
        }

        if (cType is null)
        {
            Report(pending, "the argument " + argument.Name + " names no enum, and no integer constant starts with " + prefix);
            return null;
        }

        return builder.TextConstant(prefix);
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

    private void RecordSite(Place place, Applied item)
    {
        Module module = Module;
        if (place.Kind == PlaceKind.Parameter && item.Name == DefaultAnnotation)
        {
            _sites.Add(new AnnotationSite(module.Text(module.Functions[place.Index].Key), string.Empty, place.Member, item.Name, item.Where));
        }
        else if (place.Kind == PlaceKind.Field && item.Name.StartsWith(AnnotationVocabulary.Namespace + CallbackMark, StringComparison.Ordinal) && item.Name.EndsWith(".default", StringComparison.Ordinal))
        {
            string index = item.Name[(AnnotationVocabulary.Namespace.Length + CallbackMark.Length)..item.Name.IndexOf('.', AnnotationVocabulary.Namespace.Length)];
            StructDecl declaration = module.Structs[place.Index];
            _sites.Add(new AnnotationSite(module.Text(declaration.Key), module.Text(module.Fields[declaration.Fields.Start + place.Member].Name), int.Parse(index, CultureInfo.InvariantCulture), item.Name, item.Where));
        }
    }

    private IEnumerable<string> AnnotatedCallbacks(Place place, string annotation)
    {
        Module module = Module;
        TypeId type = place.Kind switch
        {
            PlaceKind.Parameter => module.Params[module.Functions[place.Index].Params.Start + place.Member].Type,
            PlaceKind.Field => module.Fields[module.Structs[place.Index].Fields.Start + place.Member].Type,
            _ => TypeId.None,
        };
        if (type == TypeId.None || module.Types[type.Index].Kind != Ir.TypeKind.Fn)
        {
            yield break;
        }

        if (place.Kind == PlaceKind.Parameter)
        {
            yield return CAttributePrefix + AnnotatedMark;
        }

        string path = CAttributePrefix;
        foreach (string step in annotation[AnnotationVocabulary.Namespace.Length..].Split(CallbackSeparator))
        {
            if (!step.StartsWith(CallbackMark, StringComparison.Ordinal) || !int.TryParse(step[CallbackMark.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int position))
            {
                yield break;
            }

            type = SigParam.Decode(module.TypeLists[module.Sigs[module.Types[type.Index].A].Params.Index][position]).Type;
            if (module.Types[type.Index].Kind != Ir.TypeKind.Fn)
            {
                yield break;
            }

            path += step + CallbackSeparator;
            yield return path + AnnotatedMark;
        }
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
