using System.Globalization;
using CDelta.Ir;

namespace CDelta.Projection;

public static class ProjectionAnalyzer
{
    public const string ReasonSkip = "skip";
    public const string ReasonVariadic = "variadic";
    public const string ReasonKept = "ann.kept";
    public const string ReasonTable = "ann.table";
    public const string ReasonContext = "ann.context";
    public const string ReasonTag = "ann.tag";
    public const string ReasonRawPointer = "raw pointer";
    public const string ReasonSequence = "ann.sequence";
    public const string ReasonSize = "ann.size";
    public const string ReasonOwned = "ann.owned";
    public const string ReasonConsumes = "ann.consumes";
    private const string ReasonText = "ann.text";
    private const int ReleaseSlotParameters = 2;
    public const string ReasonDuplicate = "duplicate";
    public const string ReasonLayout = "layout";
    public const string ReasonForeign = "foreign";

    private const string AnnotationOut = "ann.out";
    private const string SuccessZero = "zero";
    private const string SuccessNonNegative = "nonnegative";
    private const string ScopeCall = "call";
    private const string ScopeOwner = "owner";
    private const string ScopeKept = "kept";
    private const string ScopeOnce = "once";
    private const string ScopeCopied = "copied";
    private const string ScopeReplaced = "replaced";
    private const string TypedTableWord = "table";
    private const string ReasonTyped = "ann.typed";
    private const string SlotSuffix = "Slot";
    private const int TextPointerDepth = 1;
    private const string LentOwner = "lent";

    public static ProjectionAnalysis Analyze(Module module, IReadOnlyList<ProjectionConstant> constants, ProjectionOptions options, string projectNamespace, IReadOnlyList<string> only)
    {
        var analysis = new ProjectionAnalysis(module, options, projectNamespace);
        var run = new Run(module, constants, options, analysis, only);
        run.Execute();
        return analysis;
    }

    private sealed class Run(Module module, IReadOnlyList<ProjectionConstant> allConstants, ProjectionOptions options, ProjectionAnalysis analysis, IReadOnlyList<string> only)
    {
        private readonly List<ProjectionConstant> _constants = KeptConstants(allConstants, only);
        private readonly List<string> _functionKeys = KeptKeys(module.FunctionsByKey.Keys, only);
        private readonly HashSet<string> _enums = [];
        private readonly HashSet<string> _structs = [];
        private readonly HashSet<int> _seenTypes = [];
        private readonly HashSet<int> _seenFieldTypes = [];
        private readonly List<HashSet<Int128>> _successes = [];
        private readonly List<bool> _nonNegative = [];
        private readonly Dictionary<string, (string Context, HashSet<string> Callbacks)> _contextFields = [];
        private readonly Dictionary<(string Struct, string Field), long> _elementIndexes = [];

        public void Execute()
        {
            CollectReachable();
            FindSizeFields();
            FindOwnersAndTables();
            FindTableFields();
            FindContextStructs();
            FindStructMethods();
            FindStructs();
            foreach (string key in _functionKeys)
            {
                FunctionShape shape = Shape(module.Functions[module.FunctionsByKey[key].Index], key);
                analysis.Functions.Add(shape);
                FindMisplacedDefaults(shape, key, string.Empty);
            }

            FinishStatusTypes();
            FindCallbackStatuses();
            HoldCallbacks();
            RefuseSkippedTypes();
            FindExports();
            RefuseDuplicates();
            analysis.Constants.AddRange(_constants);
            AddAnnotationEnums();
            var enumKeys = new List<string>(_enums);
            enumKeys.Sort(StringComparer.Ordinal);
            analysis.Enums.AddRange(enumKeys);
            foreach (FunctionShape shape in analysis.Functions)
            {
                if (!shape.IsProjected && !shape.Release)
                {
                    analysis.Refusals.Add(new Refusal(shape.Key, shape.Refusal));
                }
            }

            foreach (string key in _enums)
            {
                if (options.Skip.Contains(key))
                {
                    analysis.Refusals.Add(new Refusal(key, ReasonSkip));
                }
            }

            foreach (OwnerInfo owner in analysis.Owners.DistinctBy(owner => owner.Key))
            {
                if (options.Skip.Contains(owner.Key))
                {
                    analysis.Refusals.Add(new Refusal(owner.Key, ReasonSkip));
                }
            }

            foreach (ProjectionConstant constant in _constants)
            {
                if (options.Skip.Contains(constant.Name))
                {
                    analysis.Refusals.Add(new Refusal(constant.Name, ReasonSkip));
                }
            }

            analysis.Refusals.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        }

        private static List<ProjectionConstant> KeptConstants(IReadOnlyList<ProjectionConstant> all, IReadOnlyList<string> only)
        {
            var kept = new List<ProjectionConstant>();
            foreach (ProjectionConstant constant in all)
            {
                if (Keeps(constant.Name, only))
                {
                    kept.Add(constant);
                }
            }

            return kept;
        }

        private static List<string> KeptKeys(IEnumerable<string> keys, IReadOnlyList<string> only)
        {
            var kept = new List<string>();
            foreach (string key in keys)
            {
                if (Keeps(key, only))
                {
                    kept.Add(key);
                }
            }

            kept.Sort(StringComparer.Ordinal);
            return kept;
        }

        private static bool Keeps(string name, IReadOnlyList<string> only)
        {
            if (only.Count == 0)
            {
                return true;
            }

            foreach (string prefix in only)
            {
                if (name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private void CollectReachable()
        {
            foreach (string key in KeptKeys(module.EnumsByKey.Keys, only))
            {
                _enums.Add(key);
            }

            foreach (string key in _functionKeys)
            {
                FunctionDecl function = module.Functions[module.FunctionsByKey[key].Index];
                Reach(function.Return);
                ReachAnnotations(function.Attributes);
                for (int i = 0; i < function.Params.Count; i++)
                {
                    ParamDecl parameter = module.Params[function.Params.Start + i];
                    Reach(parameter.Type);
                    ReachAnnotations(parameter.Attributes);
                }
            }

            foreach (string key in KeptKeys(module.StructsByKey.Keys, only))
            {
                ReachSlots(key);
            }
        }

        private void ReachSlots(string key)
        {
            StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
            if (options.Skip.Contains(key) || !new AnnotationSet(module, declaration.Attributes).Has("ann.table") || TableShell(key) is not { } shell || HasData(declaration, shell.SizeField))
            {
                return;
            }

            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                if (module.Types[field.Type.Index].Kind != TypeKind.Fn || new AnnotationSet(module, field.Attributes).Has("ann.hidden"))
                {
                    continue;
                }

                SigNode sig = module.Sigs[module.Types[field.Type.Index].A];
                Reach(sig.Return);
                foreach (int encoded in module.TypeLists[sig.Params.Index])
                {
                    Reach(SigParam.Decode(encoded).Type);
                }
            }
        }

        private void ReachAnnotations(IdRange range)
        {
            var set = new AnnotationSet(module, range);
            foreach (string name in new[] { "ann.enum", "ann.flags", "ann.status" })
            {
                if (set.TypeArgument(name, "type") is { } type)
                {
                    Reach(type);
                }
            }
        }

        private void AddAnnotationEnums()
        {
            foreach (StatusType status in analysis.StatusTypes)
            {
                if (status.FromEnum)
                {
                    _enums.Add(status.Key);
                }
            }
        }

        private void Reach(TypeId type, bool field = false)
        {
            if (!(field ? _seenFieldTypes : _seenTypes).Add(type.Index))
            {
                return;
            }

            TypeNode node = module.Types[type.Index];
            switch (node.Kind)
            {
                case TypeKind.Ptr or TypeKind.Slice or TypeKind.Array or TypeKind.Optional:
                    Reach(new TypeId(node.A), field);
                    break;
                case TypeKind.Enum:
                    if (!field)
                    {
                        _enums.Add(module.Text(module.Enums[node.A].Key));
                    }

                    break;
                case TypeKind.Struct:
                    StructDecl declaration = module.Structs[node.A];
                    _structs.Add(module.Text(declaration.Key));
                    for (int i = 0; i < declaration.Fields.Count; i++)
                    {
                        Reach(module.Fields[declaration.Fields.Start + i].Type, true);
                    }

                    break;
            }
        }

        private bool HasData(StructDecl declaration, string sizeField)
        {
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                var set = new AnnotationSet(module, field.Attributes);
                if (module.Types[field.Type.Index].Kind != TypeKind.Fn && module.Text(field.Name) != sizeField && !set.Has("ann.hidden") && !set.Has("ann.context"))
                {
                    return true;
                }
            }

            return false;
        }

        private static List<string> SortedKeys(IEnumerable<string> keys)
        {
            var list = new List<string>(keys);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        private int TableOfPointer(TypeId type)
        {
            TypeNode node = module.Types[type.Index];
            if (node.Kind != TypeKind.Ptr || module.Types[node.A].Kind != TypeKind.Struct)
            {
                return -1;
            }

            StructDecl pointee = module.Structs[module.Types[node.A].A];
            int direct = analysis.TableOf(module.Text(pointee.Key));
            if (direct >= 0)
            {
                return analysis.Tables[direct].Form == TableForm.Object ? -1 : direct;
            }

            if (pointee.Fields.Count == 0 || module.Types[module.Fields[pointee.Fields.Start].Type.Index] is not { Kind: TypeKind.Ptr } first || module.Types[first.A].Kind != TypeKind.Struct)
            {
                return -1;
            }

            int held = analysis.TableOf(module.Text(module.Structs[module.Types[first.A].A].Key));
            return held >= 0 && analysis.Tables[held].Form == TableForm.Object ? held : -1;
        }

        private void FindTables()
        {
            var candidates = new List<string>();
            foreach (string key in KeptKeys(module.StructsByKey.Keys, only))
            {
                StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
                if (!new AnnotationSet(module, declaration.Attributes).Has("ann.table"))
                {
                    continue;
                }

                if (options.Skip.Contains(key))
                {
                    analysis.Refusals.Add(new Refusal(key, ReasonSkip));
                    continue;
                }

                candidates.Add(key);
            }

            while (true)
            {
                analysis.Tables.Clear();
                foreach (string key in candidates)
                {
                    if (TableShell(key) is { } shell)
                    {
                        analysis.Tables.Add(shell);
                    }
                }

                var failed = new List<string>();
                foreach (string key in candidates)
                {
                    int index = analysis.TableOf(key);
                    if (index < 0 || !FillTable(analysis.Tables[index], module.Structs[module.StructsByKey[key].Index]))
                    {
                        failed.Add(key);
                    }
                }

                if (failed.Count == 0)
                {
                    foreach (TableShape table in analysis.Tables)
                    {
                        analysis.Refusals.AddRange(table.Refused);
                    }

                    return;
                }

                foreach (string key in failed)
                {
                    candidates.Remove(key);
                    analysis.Refusals.Add(new Refusal(key, ReasonTable));
                }
            }
        }

        private void FindSizeFields()
        {
            foreach (string key in module.StructsByKey.Keys)
            {
                StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
                var attributes = new AnnotationSet(module, declaration.Attributes);
                if (!attributes.Has("ann.size") || attributes.Has("ann.table") || attributes.Has("ann.owner"))
                {
                    continue;
                }

                int field = FieldSibling(declaration, attributes.Argument("ann.size", "field"));
                analysis.SizeFields[key] = field >= 0 && IsInteger(module.Types[module.Fields[declaration.Fields.Start + field].Type.Index].Kind) ? field : -1;
            }
        }

        private static bool IsInteger(TypeKind kind) => kind != TypeKind.Bool && kind is not (TypeKind.F32 or TypeKind.F64) && (IsFixedBufferElement(kind) || kind is TypeKind.ISize or TypeKind.USize or TypeKind.CLong or TypeKind.CULong);

        private TypeId? ViewElement(AnnotationSet set, TypeId type) =>
            set.Has(AnnotationOut) && set.Has("ann.sequence") && module.Types[type.Index] is { Kind: TypeKind.Ptr } written && module.Types[written.A] is { Kind: TypeKind.Ptr } sequence
                && IsViewElement(new TypeId(sequence.A), set)
                ? new TypeId(sequence.A)
                : null;

        private bool IsViewElement(TypeId element, AnnotationSet set)
        {
            TypeNode node = module.Types[element.Index];
            if (node.Kind != TypeKind.Ptr || module.Types[node.A].Kind != TypeKind.Struct || set.Has("ann.text") || set.Has("ann.owned"))
            {
                return false;
            }

            StructDecl pointee = module.Structs[module.Types[node.A].A];
            return !IsOwnedPointer(element) && analysis.ElementHandleOf(element) < 0 && TableOfPointer(element) < 0 && !new AnnotationSet(module, pointee.Attributes).Has("ann.table");
        }

        private void FindTableFields()
        {
            foreach (string key in SortedKeys(_structs))
            {
                if (analysis.TableOf(key) >= 0)
                {
                    continue;
                }

                StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    FieldDecl field = module.Fields[declaration.Fields.Start + i];
                    if (module.Types[field.Type.Index].Kind == TypeKind.Ptr && TableOfPointer(field.Type) is var table and >= 0 && analysis.Tables[table].Form != TableForm.Context)
                    {
                        analysis.TableFields.Add(new TableField(key, module.Text(field.Name), table));
                    }
                }
            }
        }

        private void FindContextStructs()
        {
            foreach (string key in SortedKeys(_structs))
            {
                StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
                var attributes = new AnnotationSet(module, declaration.Attributes);
                if (analysis.TableOf(key) >= 0 || analysis.AnyOwnerOf(key) >= 0 || options.Skip.Contains(key) || options.Types.ContainsKey(key) || attributes.Has("ann.table") || attributes.Has("ann.owner"))
                {
                    continue;
                }

                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    FieldDecl field = module.Fields[declaration.Fields.Start + i];
                    var set = new AnnotationSet(module, field.Attributes);
                    if (!set.Has("ann.context") || module.Types[field.Type.Index].Kind != TypeKind.Ptr || set.Integer("ann.context", "index") is not { } index)
                    {
                        continue;
                    }

                    if (ContextTableOf(key, declaration, module.Text(field.Name), set, (int)index) is { } table)
                    {
                        analysis.ContextTables.Add(table);
                        analysis.Refusals.AddRange(table.Refused);
                    }

                    break;
                }
            }
        }

        private TableShape? ContextTableOf(string key, StructDecl declaration, string contextName, AnnotationSet contextSet, int index)
        {
            List<ConstNode> named = contextSet.Arguments("ann.context", "callback");
            var callbacks = new HashSet<string>();
            var table = new TableShape { Key = key, Form = TableForm.Context, SizeField = string.Empty, Name = analysis.TypeName(key), KeptPastCall = contextSet.Word("ann.context", "scope") != ScopeCall };
            var elements = new List<(ElementList List, SlotShape? Slot, string Reason)>();
            foreach (ConstNode argument in named)
            {
                if (ElementPathOf(argument) is var (listName, elementName))
                {
                    if (ElementSlotOf(declaration, listName, elementName, index) is not { } element)
                    {
                        return null;
                    }

                    elements.Add(element);
                    continue;
                }

                int position = FieldSibling(declaration, argument);
                if (position < 0)
                {
                    return null;
                }

                FieldDecl callback = module.Fields[declaration.Fields.Start + position];
                if (module.Types[callback.Type.Index].Kind != TypeKind.Fn)
                {
                    return null;
                }

                string name = module.Text(callback.Name);
                var callbackSet = new AnnotationSet(module, callback.Attributes);
                SlotShape? slot = BuildSlot(key, callback, callbackSet, index, out string reason);
                if (slot is null && reason == ReasonTable)
                {
                    return null;
                }

                callbacks.Add(name);
                if (slot is null)
                {
                    table.Refused.Add(new Refusal(key + "." + name, reason));
                }
                else
                {
                    table.Slots.Add(slot);
                }
            }

            if (table.Slots.Count == 0 && elements.Count == 0)
            {
                analysis.Refusals.AddRange(table.Refused);
                return null;
            }

            foreach ((ElementList list, SlotShape? slot, string reason) in elements)
            {
                AddElement(table, list, slot, reason, index);
            }

            _contextFields[key] = (contextName, callbacks);
            return table;
        }

        private (string List, string Element)? ElementPathOf(ConstNode argument)
        {
            if (argument.Kind != ConstKind.Bytes)
            {
                return null;
            }

            string path = System.Text.Encoding.UTF8.GetString(module.Bytes[argument.Bytes.Index]);
            int separator = path.IndexOf('.', StringComparison.Ordinal);
            return separator < 0 ? null : (path[..separator], path[(separator + 1)..]);
        }

        private (ElementList List, SlotShape? Slot, string Reason)? ElementSlotOf(StructDecl declaration, string listName, string elementName, int index)
        {
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl list = module.Fields[declaration.Fields.Start + i];
                if (module.Text(list.Name) != listName)
                {
                    continue;
                }

                TypeNode pointer = module.Types[list.Type.Index];
                if (!new AnnotationSet(module, list.Attributes).Has("ann.sequence") || pointer.Kind != TypeKind.Ptr || module.Types[pointer.A].Kind != TypeKind.Struct)
                {
                    return null;
                }

                StructDecl element = module.Structs[module.Types[pointer.A].A];
                string elementKey = module.Text(element.Key);
                for (int j = 0; j < element.Fields.Count; j++)
                {
                    FieldDecl callback = module.Fields[element.Fields.Start + j];
                    if (module.Text(callback.Name) != elementName || module.Types[callback.Type.Index].Kind != TypeKind.Fn)
                    {
                        continue;
                    }

                    SlotShape? slot = BuildSlot(elementKey, callback, new AnnotationSet(module, callback.Attributes), index, out string reason);
                    return slot is null && reason == ReasonTable ? null : (new ElementList(listName, elementKey, elementName), slot, reason);
                }

                return null;
            }

            return null;
        }

        private void AddElement(TableShape holder, ElementList list, SlotShape? slot, string reason, int index)
        {
            string key = list.ElementKey + "." + list.ElementField;
            if (slot is null || _elementIndexes.TryGetValue((list.ElementKey, list.ElementField), out long taken) && taken != index)
            {
                if (!holder.Refused.Exists(refusal => refusal.Key == key))
                {
                    holder.Refused.Add(new Refusal(key, slot is null ? reason : ReasonContext));
                }

                return;
            }

            holder.Elements.Add(list);
            if (!_elementIndexes.TryAdd((list.ElementKey, list.ElementField), index))
            {
                return;
            }

            TableShape? table = analysis.ElementTables.Find(item => item.Key == list.ElementKey);
            if (table is null)
            {
                table = new TableShape { Key = list.ElementKey, Form = TableForm.Context, SizeField = string.Empty, Name = analysis.TypeName(list.ElementKey), KeptPastCall = true };
                analysis.ElementTables.Add(table);
            }

            table.Slots.Add(slot);
        }

        private void FindStructs()
        {
            var candidates = new List<string>();
            var refused = new Dictionary<string, string>();
            foreach (string key in SortedKeys(_structs))
            {
                StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
                if (!Projectable(key, declaration))
                {
                    continue;
                }

                if (options.RefusalOf(key) is { } unavailable)
                {
                    analysis.Refusals.Add(new Refusal(key, unavailable));
                    refused[key] = unavailable == ReasonSkip ? ReasonSkip : ReasonLayout;
                }
                else if (!HasDefaultLayout(declaration))
                {
                    analysis.Refusals.Add(new Refusal(key, ReasonLayout));
                    refused[key] = ReasonLayout;
                }
                else
                {
                    candidates.Add(key);
                }
            }

            while (true)
            {
                analysis.Structs.Clear();
                var failed = new List<(string Key, string Reason)>();
                foreach (string key in candidates)
                {
                    if (ShapeStruct(key, refused, out string reason) is { } shape)
                    {
                        analysis.Structs.Add(shape);
                    }
                    else
                    {
                        failed.Add((key, reason));
                    }
                }

                if (failed.Count == 0)
                {
                    break;
                }

                foreach ((string key, string reason) in failed)
                {
                    candidates.Remove(key);
                    refused[key] = reason;
                    analysis.Refusals.Add(new Refusal(key, reason));
                }
            }

            for (int i = analysis.ContextTables.Count - 1; i >= 0; i--)
            {
                if (analysis.StructOf(analysis.ContextTables[i].Key) < 0)
                {
                    analysis.ContextTables.RemoveAt(i);
                }
            }

            analysis.ElementTables.RemoveAll(table => analysis.StructOf(table.Key) < 0);
            foreach (StructShape shape in analysis.Structs)
            {
                shape.ContextTable = analysis.ContextTables.FindIndex(table => table.Key == shape.Key);
                shape.ElementTable = analysis.ElementTables.FindIndex(table => table.Key == shape.Key);
                foreach (StructFieldShape field in shape.Fields)
                {
                    TypeNode node = module.Types[field.Type.Index];
                    if (field.Role is StructFieldRole.Array or StructFieldRole.ArraySequence)
                    {
                        node = module.Types[node.A];
                    }

                    if (field.Role is StructFieldRole.Plain or StructFieldRole.Array or StructFieldRole.ArraySequence && node.Kind == TypeKind.Enum)
                    {
                        _enums.Add(module.Text(module.Enums[node.A].Key));
                    }
                    else if (field.Role == StructFieldRole.Enum && field.EnumKey.Length > 0)
                    {
                        _enums.Add(field.EnumKey);
                    }
                }
            }
        }

        private bool Projectable(string key, StructDecl declaration)
        {
            if (declaration.Layout == StructLayoutKind.Explicit || declaration.Fields.Count == 0 || options.Types.ContainsKey(key) || analysis.TableOf(key) >= 0 || analysis.AnyOwnerOf(key) >= 0)
            {
                return false;
            }

            var attributes = new AnnotationSet(module, declaration.Attributes);
            return !attributes.Has("ann.table") && !attributes.Has("ann.owner");
        }

        private bool HasDefaultLayout(StructDecl declaration)
        {
            if (declaration.Layout != StructLayoutKind.C)
            {
                return false;
            }

            for (int i = 0; i < declaration.Attributes.Count; i++)
            {
                if (module.Text(module.Attributes[declaration.Attributes.Start + i].Name) == IrTypes.FlexibleAttribute)
                {
                    return false;
                }
            }

            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                if (module.Fields[declaration.Fields.Start + i].BitWidth != FieldDecl.NoBits)
                {
                    return false;
                }
            }

            return true;
        }

        private StructShape? ShapeStruct(string key, Dictionary<string, string> refused, out string reason)
        {
            StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
            reason = ReasonRawPointer;
            if (analysis.SizeFields.TryGetValue(key, out int size) && size < 0)
            {
                reason = ReasonSize;
                return null;
            }

            var shape = new StructShape { Key = key, Name = analysis.TypeName(key) };
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                string name = module.Text(field.Name);
                string member = analysis.FieldName(key, name);
                if (module.Types[field.Type.Index].Kind == TypeKind.Fn && analysis.StructMethods.Exists(set => set.Key == key && set.Methods.Exists(method => method.Method == member)))
                {
                    member += SlotSuffix;
                }

                shape.Fields.Add(new StructFieldShape
                {
                    Name = name,
                    Member = member,
                    Type = field.Type,
                    Count = -1,
                    EnumKey = string.Empty,
                    Owner = -1,
                    Table = -1,
                });
            }

            var counts = new List<int>();
            for (int i = 0; i < shape.Fields.Count; i++)
            {
                StructFieldShape item = shape.Fields[i];
                if (_contextFields.TryGetValue(key, out (string Context, HashSet<string> Callbacks) contextual) && (contextual.Callbacks.Contains(item.Name) || contextual.Context == item.Name))
                {
                    item.Role = contextual.Context == item.Name ? StructFieldRole.ContextPointer : StructFieldRole.ContextSlot;
                    shape.Fields[i] = item;
                    continue;
                }

                if (_elementIndexes.ContainsKey((key, item.Name)))
                {
                    item.Role = StructFieldRole.ElementCallback;
                    shape.Fields[i] = item;
                    continue;
                }

                if (ShapeField(declaration, i, ref item, refused, counts) is { } failure)
                {
                    reason = failure;
                    return null;
                }

                shape.Fields[i] = item;
            }

            shape.ContextTable = analysis.ContextTables.FindIndex(table => table.Key == key);
            foreach (int count in counts)
            {
                StructFieldShape counter = shape.Fields[count];
                if (counter.Role == StructFieldRole.Plain)
                {
                    counter.Role = StructFieldRole.Count;
                    shape.Fields[count] = counter;
                }
            }

            return shape;
        }

        private string? ShapeField(StructDecl declaration, int index, ref StructFieldShape item, Dictionary<string, string> refused, List<int> counts)
        {
            FieldDecl field = module.Fields[declaration.Fields.Start + index];
            var set = new AnnotationSet(module, field.Attributes);
            TypeNode type = module.Types[field.Type.Index];
            if (set.Has("ann.hidden") || analysis.SizeFields.TryGetValue(module.Text(declaration.Key), out int size) && size == index)
            {
                item.Role = StructFieldRole.Hidden;
                return null;
            }

            switch (type.Kind)
            {
                case TypeKind.Fn:
                    item.Role = StructFieldRole.Function;
                    return null;
                case TypeKind.Array:
                    item.Role = StructFieldRole.Array;
                    if (set.Has("ann.sequence") && !set.Has("ann.text"))
                    {
                        int length = SequenceCount(declaration, set);
                        if (length < 0)
                        {
                            return ReasonRawPointer;
                        }

                        item.Role = StructFieldRole.ArraySequence;
                        item.Count = length;
                        item.ConstPointee = module.Types[type.A].Flags.HasFlag(TypeFlags.Const);
                        counts.Add(length);
                    }

                    return ShapeArrayElement(new TypeId(type.A), ref item, refused);
                case TypeKind.Ptr:
                    if (set.Has("ann.sequence") && IsViewElement(new TypeId(type.A), set))
                    {
                        return ReasonSequence;
                    }

                    if (analysis.HoldsSize(new TypeId(type.A)))
                    {
                        return ReasonSize;
                    }

                    return ShapePointerField(declaration, set, type, ref item, counts) ? null : ReasonRawPointer;
                case TypeKind.Struct:
                    return refused.ContainsKey(module.Text(module.Structs[type.A].Key)) ? ReasonLayout : null;
            }

            if (set.TypeArgument("ann.enum", "type") is { } enumType)
            {
                item.Role = StructFieldRole.Enum;
                item.EnumKey = EnumKeyOf(enumType);
            }
            else if (set.TypeArgument("ann.flags", "type") is { } flagsType)
            {
                item.Role = StructFieldRole.Enum;
                item.EnumKey = EnumKeyOf(flagsType);
            }
            else if (set.Has("ann.bool") && type.Kind != TypeKind.Bool && type.Kind != TypeKind.Enum)
            {
                item.Role = StructFieldRole.Bool;
            }

            return null;
        }

        private string? ShapeArrayElement(TypeId element, ref StructFieldShape item, Dictionary<string, string> refused)
        {
            TypeNode node = module.Types[element.Index];
            switch (node.Kind)
            {
                case TypeKind.Enum:
                    return null;
                case TypeKind.Struct:
                    return refused.ContainsKey(module.Text(module.Structs[node.A].Key)) ? ReasonLayout : null;
                case TypeKind.Ptr:
                    int owner = OwnerOfPointer(element);
                    if (owner < 0 || analysis.Owners[owner].SlotTable.Length > 0)
                    {
                        return ReasonRawPointer;
                    }

                    item.Owner = owner;
                    return null;
                default:
                    return IsFixedBufferElement(node.Kind) ? null : ReasonRawPointer;
            }
        }

        private int SequenceCount(StructDecl declaration, AnnotationSet set)
        {
            int count = FieldSibling(declaration, set.Argument("ann.sequence", "count"));
            return count < 0 || module.Types[module.Fields[declaration.Fields.Start + count].Type.Index].Kind is TypeKind.Ptr or TypeKind.Fn or TypeKind.Array or TypeKind.Struct or TypeKind.Enum ? -1 : count;
        }

        private bool ShapePointerField(StructDecl declaration, AnnotationSet set, TypeNode type, ref StructFieldShape item, List<int> counts)
        {
            bool texts = set.Has("ann.text") && set.Integer("ann.text", "depth") == TextPointerDepth;
            if (set.Has("ann.sequence"))
            {
                int count = SequenceCount(declaration, set);
                if (count < 0
                    || (texts ? TextArrayRefusal(new TypeId(type.A)) : ElementRefusal(new TypeId(type.A), false, true, set)) is not null)
                {
                    return false;
                }

                item.Role = texts ? StructFieldRole.TextSequence : StructFieldRole.Sequence;
                item.Count = count;
                item.ConstPointee = module.Types[type.A].Flags.HasFlag(TypeFlags.Const) || type.Flags.HasFlag(TypeFlags.Const);
                counts.Add(count);
                return true;
            }

            int owner = set.Has("ann.borrowed") && analysis.LentOf(item.Type) is var lent and >= 0 ? lent : OwnerOfPointer(item.Type);
            if (owner >= 0 && analysis.Owners[owner].SlotTable.Length > 0)
            {
                return false;
            }

            if (owner >= 0)
            {
                item.Role = StructFieldRole.Owner;
                item.Owner = owner;
                return true;
            }

            if (TableOfPointer(item.Type) is var table and >= 0 && analysis.Tables[table].Form != TableForm.Context)
            {
                item.Role = StructFieldRole.Table;
                item.Table = table;
                return true;
            }

            if (set.Has("ann.text") && (set.Integer("ann.text", "depth") ?? 0) == 0)
            {
                item.Role = StructFieldRole.Text;
                item.Optional = set.Has("ann.optional");
                return true;
            }

            item.Optional = set.Has("ann.optional");
            item.ConstPointee = IsConstPointee(type);
            if (module.Types[type.A].Kind == TypeKind.Void)
            {
                if (set.Has("ann.typed"))
                {
                    item.Role = StructFieldRole.TypedPointer;
                    return !IsTypedTable(set);
                }

                item.Role = StructFieldRole.Address;
                return set.Has("ann.borrowed");
            }

            if (IsViewedStruct(item.Type, set) && !set.Has("ann.text"))
            {
                item.Role = StructFieldRole.StructPointer;
                return true;
            }

            return false;
        }

        private int FieldSibling(StructDecl declaration, ConstNode? argument)
        {
            if (argument is not { } node)
            {
                return -1;
            }

            if (node.Kind == ConstKind.Int)
            {
                return node.Value >= 0 && node.Value < declaration.Fields.Count ? (int)node.Value : -1;
            }

            if (node.Kind != ConstKind.Bytes)
            {
                return -1;
            }

            string name = System.Text.Encoding.UTF8.GetString(module.Bytes[node.Bytes.Index]);
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                if (module.Text(module.Fields[declaration.Fields.Start + i].Name) == name)
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool IsFixedBufferElement(TypeKind kind) =>
            kind is TypeKind.Bool or TypeKind.I8 or TypeKind.U8 or TypeKind.I16 or TypeKind.U16 or TypeKind.I32 or TypeKind.U32 or TypeKind.I64 or TypeKind.U64
                or TypeKind.F32 or TypeKind.F64 or TypeKind.CChar or TypeKind.CSChar or TypeKind.CUChar or TypeKind.CShort or TypeKind.CUShort or TypeKind.CInt or TypeKind.CUInt or TypeKind.CLongLong or TypeKind.CULongLong;

        private void FindStructMethods()
        {
            foreach (string key in SortedKeys(_structs))
            {
                StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
                if (analysis.TableOf(key) >= 0 || options.Skip.Contains(key) || new AnnotationSet(module, declaration.Attributes).Has("ann.table") || analysis.AnyOwnerOf(key) >= 0)
                {
                    continue;
                }

                bool slots = false;
                bool data = false;
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    bool function = module.Types[module.Fields[declaration.Fields.Start + i].Type.Index].Kind == TypeKind.Fn;
                    slots |= function;
                    data |= !function;
                }

                if (!slots || !data)
                {
                    continue;
                }

                var set = new StructMethods(key);
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    FieldDecl field = module.Fields[declaration.Fields.Start + i];
                    var fieldSet = new AnnotationSet(module, field.Attributes);
                    if (module.Types[field.Type.Index].Kind != TypeKind.Fn || fieldSet.Has("ann.hidden") || _elementIndexes.ContainsKey((key, module.Text(field.Name))) || _contextFields.TryGetValue(key, out (string Context, HashSet<string> Callbacks) contextual) && contextual.Callbacks.Contains(module.Text(field.Name)))
                    {
                        continue;
                    }

                    Sig sig = SigOfSlot(field);
                    int self = Array.FindIndex(sig.Types, type => module.Types[type.Index] is { Kind: TypeKind.Ptr } pointer && module.Types[pointer.A] is { Kind: TypeKind.Struct } pointee && module.Text(module.Structs[pointee.A].Key) == key);
                    if (self < 0)
                    {
                        continue;
                    }

                    if (analysis.HoldsSize(new TypeId(module.Types[sig.Types[self].Index].A)))
                    {
                        analysis.Refusals.Add(new Refusal(key + "." + module.Text(field.Name), ReasonSize));
                        continue;
                    }

                    SlotShape? method = BuildSlot(key, field, fieldSet, self, out string reason, false);
                    if (method is null)
                    {
                        analysis.Refusals.Add(new Refusal(key + "." + module.Text(field.Name), reason == ReasonTable ? ReasonRawPointer : reason));
                        continue;
                    }

                    set.Methods.Add(method);
                }

                if (set.Methods.Count > 0)
                {
                    analysis.StructMethods.Add(set);
                }
            }
        }

        private TableShape? TableShell(string key)
        {
            StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
            var attributes = new AnnotationSet(module, declaration.Attributes);
            (string Argument, TableForm Form)[] forms = [("self", TableForm.Self), ("context", TableForm.Context), ("object", TableForm.Object)];
            int chosen = Array.FindIndex(forms, form => attributes.Argument("ann.table", form.Argument) is not null);
            if (chosen < 0)
            {
                return null;
            }

            string sizeField = string.Empty;
            if (attributes.Argument("ann.table", "size") is { } size)
            {
                sizeField = size.Kind == ConstKind.Bytes
                    ? System.Text.Encoding.UTF8.GetString(module.Bytes[size.Bytes.Index])
                    : size.Kind == ConstKind.Int && size.Value >= 0 && size.Value < declaration.Fields.Count ? module.Text(module.Fields[declaration.Fields.Start + (int)size.Value].Name) : string.Empty;
            }

            string contextField = string.Empty;
            for (int i = 0; i < declaration.Fields.Count && forms[chosen].Form == TableForm.Context; i++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                if (new AnnotationSet(module, field.Attributes).Has("ann.context") && module.Types[field.Type.Index].Kind == TypeKind.Ptr)
                {
                    contextField = module.Text(field.Name);
                }
            }

            return new TableShape
            {
                Key = key,
                Form = contextField.Length > 0 ? TableForm.ContextField : forms[chosen].Form,
                SizeField = sizeField,
                ContextField = contextField,
                Name = analysis.TypeName(key),
            };
        }

        private bool FillTable(TableShape table, StructDecl declaration)
        {
            string formArgument = table.Form switch { TableForm.Self => "self", TableForm.Object => "object", _ => "context" };
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                var set = new AnnotationSet(module, field.Attributes);
                string name = module.Text(field.Name);
                if (name == table.SizeField || set.Has("ann.hidden") || set.Has("ann.context"))
                {
                    continue;
                }

                if (module.Types[field.Type.Index].Kind != TypeKind.Fn)
                {
                    return false;
                }

                int objectIndex = (int)(set.Integer("ann.slot", formArgument) ?? -1);
                SlotShape? slot = BuildSlot(table.Key, field, set, objectIndex, out string reason);
                if (slot is null && reason == ReasonTable)
                {
                    return false;
                }

                if (slot is null)
                {
                    table.Refused.Add(new Refusal(table.Key + "." + name, reason));
                    continue;
                }

                table.Slots.Add(slot);
            }

            return true;
        }

        private SlotShape? BuildSlot(string key, FieldDecl field, AnnotationSet fieldSet, int objectIndex, out string reason, bool dispatched = true)
        {
            reason = ReasonTable;
            string name = module.Text(field.Name);
            Sig sig = SigOfSlot(field);
            if (objectIndex < 0 || objectIndex >= sig.Count || module.Types[sig.Types[objectIndex].Index].Kind != TypeKind.Ptr)
            {
                return null;
            }

            var shape = new FunctionShape
            {
                Function = default,
                RawReturn = sig.Return,
                Key = key + "." + name,
                Refusal = string.Empty,
                Receiver = FunctionShape.None,
                Status = FunctionShape.None,
                ReturnOwner = FunctionShape.None,
                ReturnEnumKey = string.Empty,
                ReturnTable = FunctionShape.None,
                Params = [],
                Successes = [],
                EnumerateCount = FunctionShape.None,
                EnumerateItems = FunctionShape.None,
            };
            Reach(sig.Return);
            ReachAnnotations(field.Attributes);
            for (int i = 0; i < sig.Count; i++)
            {
                Reach(sig.Types[i]);
                foreach (string annotation in new[] { "ann.enum", "ann.flags", "ann.status" })
                {
                    if (sig.Sets[i].TypeArgument(annotation, "type") is { } annotated)
                    {
                        Reach(annotated);
                    }
                }
            }

            ShapeParams(sig, shape.Key, ref shape, objectIndex);
            if (dispatched)
            {
                OverBytes(shape.Params);
            }

            ShapeReturn(sig, ref shape);
            if (shape.IsTypedTable)
            {
                Refuse(ref shape, ReasonTyped);
            }

            shape.ReturnBytes = dispatched && shape.Return == ReturnRole.Typed;
            if (shape.Params.Exists(item => item.Role == ParamRole.Callback && item.Scope == CallbackScope.Copied))
            {
                Refuse(ref shape, ReasonContext);
            }

            if (shape.Refusal.Length > 0)
            {
                reason = shape.Refusal;
                return null;
            }

            FindMisplacedDefaults(shape, key, name);

            return new SlotShape
            {
                Field = name,
                Method = analysis.SlotName(key, name),
                Type = field.Type,
                ObjectIndex = objectIndex,
                Optional = fieldSet.Has("ann.optional"),
                Shape = shape,
                ReverseRefusal = ReverseRefusal(shape, key, name),
            };
        }

        private static void OverBytes(List<ParamShape> parameters)
        {
            for (int i = 0; i < parameters.Count; i++)
            {
                ParamShape item = parameters[i];
                item.Bytes = item.Role == ParamRole.Typed || item.TypedOut;
                parameters[i] = item;
            }
        }

        private void FindMisplacedDefaults(FunctionShape shape, string owner, string field)
        {
            if (!shape.IsProjected || shape.Release)
            {
                return;
            }

            int outs = 0;
            foreach (ParamShape item in shape.Params)
            {
                outs += item.Role == ParamRole.Out ? 1 : 0;
            }

            bool folded = shape.Return == ReturnRole.Status && shape.Successes.Count == 1 && !shape.StatusNonNegative && outs == 1 && shape.EnumerateCount < 0;
            int defaulted = -1;
            foreach (ParamShape item in shape.Params)
            {
                bool visible = item.Role switch
                {
                    ParamRole.Receiver or ParamRole.Count or ParamRole.ReturnCount or ParamRole.Written or ParamRole.Context or ParamRole.ContextSize or ParamRole.TableContext or ParamRole.Object or ParamRole.Dropped => false,
                    ParamRole.Out => !folded || item.PointerOut,
                    _ => true,
                };
                if (!visible)
                {
                    continue;
                }

                if (item.Default is not null && item.Role is ParamRole.Plain or ParamRole.OptionalRef)
                {
                    defaulted = item.Index;
                }
                else if (defaulted >= 0)
                {
                    analysis.MisplacedDefaults.Add(new MisplacedDefault(owner, field, defaulted, item.Name));
                    return;
                }
            }
        }

        private string ReverseRefusal(FunctionShape shape, string table, string slot)
        {
            if (shape.EnumerateCount >= 0)
            {
                return "ann.enumerate";
            }

            if (shape.Return == ReturnRole.View || shape.Params.Exists(item => item.View))
            {
                return ReasonSequence;
            }

            if (shape.Return == ReturnRole.Text || shape.Params.Exists(item => item.Text))
            {
                return "text return";
            }

            if (shape.Params.Exists(item => item.Role == ParamRole.Typed && !item.Bytes) || shape.IsTypedTable)
            {
                return "typed pointer";
            }

            foreach (ParamShape item in shape.Params)
            {
                switch (item.Role)
                {
                    case ParamRole.Callback when item.Scope == CallbackScope.Copied:
                        return ReasonContext;
                    case ParamRole.TextSequence or ParamRole.TextArray:
                        return "text sequence";
                    case ParamRole.Plain when item.Owner >= 0 && EndsElsewhere(analysis.Owners[item.Owner], table, slot):
                        return ReasonOwned;
                    case ParamRole.Sequence when item.Count < 0 || item.Written >= 0 || shape.Params[item.Count].Role != ParamRole.Count || module.Types[shape.Params[item.Count].Type.Index].Kind == TypeKind.Ptr:
                        return "sequence the caller fills";
                }
            }

            return string.Empty;
        }

        private static bool EndsElsewhere(OwnerInfo owner, string table, string slot) =>
            owner.SlotTable.Length > 0 && (owner.SlotTable != table || owner.Release != slot);

        private void FindOwnersAndTables()
        {
            var unended = new HashSet<(string Key, string Table)>();
            int refusals = analysis.Refusals.Count;
            while (true)
            {
                FindOwners(unended);
                FindTables();
                List<(string Key, string Table)> lost = [.. analysis.Owners.Where(owner => owner.SlotTable.Length > 0 && !HasRelease(owner)).Select(owner => (owner.Key, owner.SlotTable))];
                if (lost.Count == 0)
                {
                    return;
                }

                unended.UnionWith(lost);
                analysis.Owners.Clear();
                analysis.MisplacedDefaults.Clear();
                analysis.Refusals.RemoveRange(refusals, analysis.Refusals.Count - refusals);
            }
        }

        private bool HasRelease(OwnerInfo owner) =>
            analysis.TableOf(owner.SlotTable) is var table and >= 0 && analysis.Tables[table].Slots.Exists(slot => slot.Field == owner.Release);

        private void FindOwners(HashSet<(string Key, string Table)> unended)
        {
            var seen = new Dictionary<(string Key, string Table), OwnerInfo>();
            var endedByOwnerStruct = new HashSet<string>(StringComparer.Ordinal);
            foreach (string key in _functionKeys)
            {
                FunctionDecl function = module.Functions[module.FunctionsByKey[key].Index];
                var attributes = new AnnotationSet(module, function.Attributes);
                if (attributes.FunctionArgument("ann.owned", "release") is { } release)
                {
                    AddOwner(seen, function.Return, release);
                }

                for (int i = 0; i < function.Params.Count; i++)
                {
                    ParamDecl parameter = module.Params[function.Params.Start + i];
                    AddOutputOwner(seen, new AnnotationSet(module, parameter.Attributes), parameter.Type);
                    ForSignature(parameter.Type, (index, type) => AddOutputOwner(seen, new AnnotationSet(module, parameter.Attributes, index), type));
                }
            }

            var reached = new HashSet<string>(_structs, StringComparer.Ordinal);
            foreach (string key in KeptKeys(module.StructsByKey.Keys, only))
            {
                if (new AnnotationSet(module, module.Structs[module.StructsByKey[key].Index].Attributes).Has("ann.table"))
                {
                    reached.Add(key);
                }
            }

            foreach (string key in SortedKeys(reached))
            {
                StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
                var attributes = new AnnotationSet(module, declaration.Attributes);
                if (attributes.Has("ann.owner") && attributes.Word("ann.owner", "value") is { } value && attributes.Word("ann.owner", "release") is { } releaseField)
                {
                    foreach ((string Key, string Table) other in seen.Keys.Where(other => other.Key == key).ToList())
                    {
                        seen.Remove(other);
                    }

                    seen[(key, string.Empty)] = new OwnerInfo(key, false, releaseField, true, value);
                    if (EndedBy(declaration, value) is { Length: > 0 } ended && !IsTableStruct(ended))
                    {
                        endedByOwnerStruct.Add(ended);
                    }

                    continue;
                }

                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    FieldDecl field = module.Fields[declaration.Fields.Start + i];
                    var set = new AnnotationSet(module, field.Attributes);
                    if (module.Types[field.Type.Index].Kind == TypeKind.Fn)
                    {
                        AddSlotOwners(seen, field, set);
                        if (attributes.Has("ann.table"))
                        {
                            AddSlotReleaseOwners(seen, key, declaration, field, set, unended);
                        }
                    }
                    else if (set.FunctionArgument("ann.owned", "release") is { } fieldRelease)
                    {
                        AddOwner(seen, field.Type, fieldRelease);
                    }
                }
            }

            AddHandles(seen, reached, endedByOwnerStruct);
            analysis.Owners.AddRange(seen.Values
                .Where(owner => owner.ValueOwner || owner.SlotTable.Length == 0 || !seen.TryGetValue((owner.Key, string.Empty), out OwnerInfo whole) || !whole.ValueOwner)
                .OrderBy(owner => owner.Key, StringComparer.Ordinal)
                .ThenBy(owner => owner.SlotTable, StringComparer.Ordinal));
        }

        private string? EndedBy(StructDecl declaration, string value)
        {
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                if (module.Text(field.Name) == value)
                {
                    return PointedKey(field.Type);
                }
            }

            return null;
        }

        private bool IsTableStruct(string key) =>
            module.StructsByKey.TryGetValue(key, out StructId id) && new AnnotationSet(module, module.Structs[id.Index].Attributes).Has("ann.table");

        private void AddHandles(Dictionary<(string Key, string Table), OwnerInfo> seen, HashSet<string> reached, HashSet<string> endedByOwnerStruct)
        {
            var owned = new HashSet<string>(StringComparer.Ordinal);
            var borrowed = new Dictionary<string, bool>(StringComparer.Ordinal);
            void Handed(AnnotationSet set, TypeId type)
            {
                TypeNode node = module.Types[type.Index];
                if (node.Kind == TypeKind.Array)
                {
                    type = new TypeId(node.A);
                    node = module.Types[type.Index];
                }

                TypeId pointer = (set.Has(AnnotationOut) || set.Has("ann.sequence")) && node.Kind == TypeKind.Ptr && module.Types[node.A].Kind == TypeKind.Ptr ? new TypeId(node.A) : type;
                if (PointedKey(pointer) is not { Length: > 0 } key)
                {
                    return;
                }

                bool opaque = module.Types[module.Types[pointer.Index].A].Kind == TypeKind.Opaque;
                if (set.Has("ann.owned"))
                {
                    owned.Add(key);
                }

                if (set.Has("ann.borrowed"))
                {
                    borrowed[key] = opaque;
                }
            }

            foreach (string key in _functionKeys)
            {
                FunctionDecl function = module.Functions[module.FunctionsByKey[key].Index];
                Handed(new AnnotationSet(module, function.Attributes), function.Return);
                for (int i = 0; i < function.Params.Count; i++)
                {
                    ParamDecl parameter = module.Params[function.Params.Start + i];
                    Handed(new AnnotationSet(module, parameter.Attributes), parameter.Type);
                    ForSignature(parameter.Type, (index, type) => Handed(new AnnotationSet(module, parameter.Attributes, index), type));
                }
            }

            foreach (string key in SortedKeys(reached))
            {
                StructDecl declaration = module.Structs[module.StructsByKey[key].Index];
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    FieldDecl field = module.Fields[declaration.Fields.Start + i];
                    var set = new AnnotationSet(module, field.Attributes);
                    if (module.Types[field.Type.Index].Kind != TypeKind.Fn)
                    {
                        Handed(set, field.Type);
                        continue;
                    }

                    Handed(set, module.Sigs[module.Types[field.Type.Index].A].Return);
                    ForSignature(field.Type, (slot, type) =>
                    {
                        Handed(new AnnotationSet(module, field.Attributes, slot), type);
                        ForSignature(type, (index, inner) => Handed(new AnnotationSet(module, field.Attributes, index, slot), inner));
                    });
                }
            }

            foreach ((string key, bool opaque) in borrowed)
            {
                if (seen.Values.Any(owner => owner.Key == key && !owner.ValueOwner))
                {
                    seen[(key, LentOwner)] = new OwnerInfo(key, opaque, string.Empty, false, string.Empty, Lent: true);
                }
                else if ((opaque || endedByOwnerStruct.Contains(key)) && !owned.Contains(key))
                {
                    seen.TryAdd((key, string.Empty), new OwnerInfo(key, opaque, string.Empty, false, string.Empty));
                }
            }
        }

        private void ForSignature(TypeId type, Action<int, TypeId> visit)
        {
            if (module.Types[type.Index].Kind != TypeKind.Fn)
            {
                return;
            }

            int[] encoded = module.TypeLists[module.Sigs[module.Types[type.Index].A].Params.Index];
            for (int i = 0; i < encoded.Length; i++)
            {
                visit(i, SigParam.Decode(encoded[i]).Type);
            }
        }

        private void AddSlotReleaseOwners(Dictionary<(string Key, string Table), OwnerInfo> seen, string table, StructDecl declaration, FieldDecl field, AnnotationSet fieldSet, HashSet<(string Key, string Table)> unended)
        {
            SigNode sig = module.Sigs[module.Types[field.Type.Index].A];
            AddSlotReleaseOwner(seen, table, declaration, sig.Return, fieldSet, unended);
            int[] encoded = module.TypeLists[sig.Params.Index];
            for (int i = 0; i < encoded.Length; i++)
            {
                var set = new AnnotationSet(module, field.Attributes, i);
                TypeId type = SigParam.Decode(encoded[i]).Type;
                if (set.Has("ann.out") && module.Types[type.Index].Kind == TypeKind.Ptr)
                {
                    AddSlotReleaseOwner(seen, table, declaration, new TypeId(module.Types[type.Index].A), set, unended);
                }
            }
        }

        private void AddSlotReleaseOwner(Dictionary<(string Key, string Table), OwnerInfo> seen, string table, StructDecl declaration, TypeId pointer, AnnotationSet set, HashSet<(string Key, string Table)> unended)
        {
            if (set.Word("ann.owned", "release") is not { } release || PointedKey(pointer) is not { Length: > 0 } key || unended.Contains((key, table)) || !IsReleaseSlot(declaration, release, key))
            {
                return;
            }

            bool opaque = module.Types[module.Types[pointer.Index].A].Kind == TypeKind.Opaque;
            seen.TryAdd((key, table), new OwnerInfo(key, opaque, release, false, string.Empty, table));
        }

        private string PointedKey(TypeId pointer)
        {
            TypeNode node = module.Types[pointer.Index];
            if (node.Kind != TypeKind.Ptr)
            {
                return string.Empty;
            }

            TypeNode pointee = module.Types[node.A];
            return pointee.Kind == TypeKind.Struct ? module.Text(module.Structs[pointee.A].Key)
                : pointee.Kind == TypeKind.Opaque ? module.Text(module.Opaques[pointee.A].Key)
                : string.Empty;
        }

        private bool IsReleaseSlot(StructDecl declaration, string name, string owned)
        {
            for (int i = 0; i < declaration.Fields.Count; i++)
            {
                FieldDecl field = module.Fields[declaration.Fields.Start + i];
                if (module.Text(field.Name) != name || module.Types[field.Type.Index].Kind != TypeKind.Fn)
                {
                    continue;
                }

                SigNode sig = module.Sigs[module.Types[field.Type.Index].A];
                int[] parameters = module.TypeLists[sig.Params.Index];
                return parameters.Length == ReleaseSlotParameters
                    && parameters.Count(item => PointedKey(SigParam.Decode(item).Type) == owned) == 1
                    && module.Types[sig.Return.Index].Kind is not (TypeKind.Ptr or TypeKind.Fn);
            }

            return false;
        }

        private bool EndsAs(AnnotationSet set, int owner, FunctionShape shape)
        {
            OwnerInfo info = analysis.Owners[owner];
            if (set.Word("ann.owned", "release") is not { } release)
            {
                return info.SlotTable.Length == 0;
            }

            int dot = shape.Key.LastIndexOf('.');
            return dot > 0 && info.SlotTable == shape.Key[..dot] && info.Release == release;
        }

        private void AddSlotOwners(Dictionary<(string Key, string Table), OwnerInfo> seen, FieldDecl field, AnnotationSet fieldSet)
        {
            SigNode sig = module.Sigs[module.Types[field.Type.Index].A];
            if (fieldSet.FunctionArgument("ann.owned", "release") is { } release)
            {
                AddOwner(seen, sig.Return, release);
            }

            int[] encoded = module.TypeLists[sig.Params.Index];
            for (int i = 0; i < encoded.Length; i++)
            {
                TypeId type = SigParam.Decode(encoded[i]).Type;
                AddOutputOwner(seen, new AnnotationSet(module, field.Attributes, i), type);
                int slot = i;
                ForSignature(type, (index, parameter) => AddOutputOwner(seen, new AnnotationSet(module, field.Attributes, index, slot), parameter));
            }
        }

        private void AddOutputOwner(Dictionary<(string Key, string Table), OwnerInfo> seen, AnnotationSet set, TypeId pointer)
        {
            if (set.Has("ann.out") && set.FunctionArgument("ann.owned", "release") is { } release && module.Types[pointer.Index].Kind == TypeKind.Ptr)
            {
                AddOwner(seen, new TypeId(module.Types[pointer.Index].A), release);
            }
        }

        private void AddOwner(Dictionary<(string Key, string Table), OwnerInfo> seen, TypeId pointer, FunctionId release)
        {
            TypeNode node = module.Types[pointer.Index];
            if (node.Kind != TypeKind.Ptr)
            {
                return;
            }

            TypeNode pointee = module.Types[node.A];
            string releaseKey = module.Text(module.Functions[release.Index].Key);
            if (pointee.Kind == TypeKind.Struct)
            {
                string key = module.Text(module.Structs[pointee.A].Key);
                seen.TryAdd((key, string.Empty), new OwnerInfo(key, false, releaseKey, false, string.Empty));
            }
            else if (pointee.Kind == TypeKind.Opaque)
            {
                string key = module.Text(module.Opaques[pointee.A].Key);
                seen.TryAdd((key, string.Empty), new OwnerInfo(key, true, releaseKey, false, string.Empty));
            }
        }

        private int OwnerOfPointer(TypeId type) =>
            PointedKey(type) is { Length: > 0 } key ? analysis.OwnerOf(key) : ParamShape.None;

        private bool IsOwnedPointer(TypeId type) =>
            PointedKey(type) is { Length: > 0 } key && analysis.AnyOwnerOf(key) >= 0;

        private int OwnerHandedBy(AnnotationSet set, TypeId pointer, string declaration)
        {
            if (PointedKey(pointer) is not { Length: > 0 } key)
            {
                return ParamShape.None;
            }

            int dot = declaration.LastIndexOf('.');
            int named = dot > 0 && set.Word("ann.owned", "release") is { } release ? analysis.OwnerOfSlot(key, declaration[..dot], release) : ParamShape.None;
            if (named >= 0)
            {
                return named;
            }

            return analysis.OwnerOf(key) is var owner and >= 0 ? owner : analysis.AnyOwnerOf(key);
        }

        private int OwnerTaken(TypeId pointer, string declaration)
        {
            int dot = declaration.LastIndexOf('.');
            int released = dot > 0 && PointedKey(pointer) is { Length: > 0 } key ? analysis.OwnerOfSlot(key, declaration[..dot], declaration[(dot + 1)..]) : ParamShape.None;
            return released >= 0 ? released : OwnerOfPointer(pointer);
        }

        private bool IsRelease(string key)
        {
            foreach (OwnerInfo owner in analysis.Owners)
            {
                if (!owner.ValueOwner && owner.SlotTable.Length == 0 && owner.Release == key)
                {
                    return true;
                }
            }

            return false;
        }

        private FunctionShape Shape(FunctionDecl function, string key)
        {
            var shape = new FunctionShape
            {
                Function = module.FunctionsByKey[key],
                RawReturn = function.Return,
                Key = key,
                Refusal = string.Empty,
                Receiver = FunctionShape.None,
                Status = FunctionShape.None,
                ReturnOwner = FunctionShape.None,
                ReturnEnumKey = string.Empty,
                ReturnTable = FunctionShape.None,
                Params = [],
                Successes = [],
                EnumerateCount = FunctionShape.None,
                EnumerateItems = FunctionShape.None,
            };
            var attributes = new AnnotationSet(module, function.Attributes);
            shape.Release = IsRelease(key);
            if (options.RefusalOf(key) is { } refused)
            {
                shape.Refusal = refused;
            }
            else if (function.Variadic)
            {
                shape.Refusal = ReasonVariadic;
            }

            Sig sig = SigOf(function);
            ShapeParams(sig, key, ref shape);
            ShapeReturn(sig, ref shape);
            RefuseUnnamedTypeParameters(ref shape);
            if (shape.IsTyped && shape.IsTypedTable)
            {
                Refuse(ref shape, ReasonTyped);
            }

            return shape;
        }

        private static void RefuseUnnamedTypeParameters(ref FunctionShape shape)
        {
            int generic = shape.Params.Sum(item => item.TypedTableCallbackParams);
            if (generic == 0)
            {
                return;
            }

            List<ParamShape> callbacks = shape.Params.FindAll(item => item.Role == ParamRole.Callback);
            bool held = callbacks.Exists(item => item.TypedTableCallbackParams > 0 && (item.Scope != CallbackScope.Call || callbacks.Count(other => other.Context == item.Context) > 1));
            bool others = shape.IsTyped || shape.Return == ReturnRole.TypedTable
                || shape.Params.Exists(item => item.Role == ParamRole.TypedTable || item.TypedTable);
            if (generic > 1 || others || held)
            {
                Refuse(ref shape, ReasonTyped);
            }
        }

        private sealed class Sig
        {
            public required string[] Names { get; init; }

            public required TypeId[] Types { get; init; }

            public required AnnotationSet[] Sets { get; init; }

            public required AnnotationSet Attributes { get; init; }

            public required TypeId Return { get; init; }

            public bool Slot { get; init; }

            public required IdRange[] Ranges { get; init; }

            public int Count => Types.Length;
        }

        private Sig SigOf(FunctionDecl function)
        {
            int count = function.Params.Count;
            string[] names = new string[count];
            var types = new TypeId[count];
            var sets = new AnnotationSet[count];
            var ranges = new IdRange[count];
            for (int i = 0; i < count; i++)
            {
                ParamDecl parameter = module.Params[function.Params.Start + i];
                names[i] = module.Text(parameter.Name);
                types[i] = parameter.Type;
                ranges[i] = parameter.Attributes;
                sets[i] = new AnnotationSet(module, parameter.Attributes);
            }

            return new Sig { Names = names, Types = types, Sets = sets, Ranges = ranges, Attributes = new AnnotationSet(module, function.Attributes), Return = function.Return };
        }

        private Sig SigOfSlot(FieldDecl field)
        {
            SigNode node = module.Sigs[module.Types[field.Type.Index].A];
            int[] encoded = module.TypeLists[node.Params.Index];
            string[] names = new string[encoded.Length];
            var types = new TypeId[encoded.Length];
            var sets = new AnnotationSet[encoded.Length];
            var ranges = new IdRange[encoded.Length];
            for (int i = 0; i < encoded.Length; i++)
            {
                types[i] = SigParam.Decode(encoded[i]).Type;
                ranges[i] = field.Attributes;
                sets[i] = new AnnotationSet(module, field.Attributes, i);
                names[i] = sets[i].Word("ann.name", "value") ?? "arg" + i.ToString(CultureInfo.InvariantCulture);
            }

            return new Sig { Names = names, Types = types, Sets = sets, Ranges = ranges, Attributes = new AnnotationSet(module, field.Attributes), Return = node.Return, Slot = true };
        }

        private AnnotationSet CallbackSet(Sig sig, int index, int parameter) =>
            sig.Slot ? new AnnotationSet(module, sig.Ranges[index], parameter, index) : new AnnotationSet(module, sig.Ranges[index], parameter);

        private void ShapeParams(Sig sig, string key, ref FunctionShape shape, int objectIndex = -1)
        {
            int count = sig.Count;
            for (int i = 0; i < count; i++)
            {
                shape.Params.Add(new ParamShape
                {
                    Index = i,
                    Name = sig.Names[i],
                    Type = sig.Types[i],
                    Owner = ParamShape.None,
                    Count = ParamShape.None,
                    Written = ParamShape.None,
                    EnumKey = string.Empty,
                    Context = ParamShape.None,
                    Callback = ParamShape.None,
                    Stop = string.Empty,
                    Typedef = string.Empty,
                    TagField = string.Empty,
                    Table = ParamShape.None,
                    Holder = ParamShape.None,
                    LentUntil = ParamShape.None,
                });
            }

            if (objectIndex >= 0)
            {
                ParamShape objectItem = shape.Params[objectIndex];
                objectItem.Role = ParamRole.Object;
                shape.Params[objectIndex] = objectItem;
            }

            FindCallbacks(sig, ref shape);

            AnnotationSet attributes = sig.Attributes;
            if (attributes.Has("ann.enumerate"))
            {
                shape.EnumerateCount = Sibling(sig, attributes.Argument("ann.enumerate", "count"));
                shape.EnumerateItems = Sibling(sig, attributes.Argument("ann.enumerate", "items"));
                shape.EnumerateIncomplete = attributes.Argument("ann.enumerate", "incomplete") is { Kind: ConstKind.Int } incomplete ? incomplete.Value : null;
                if (shape.EnumerateCount < 0 || shape.EnumerateItems < 0)
                {
                    shape.EnumerateCount = FunctionShape.None;
                    shape.EnumerateItems = FunctionShape.None;
                }
            }

            bool viewed = attributes.Has("ann.sequence") && module.Types[sig.Return.Index].Kind == TypeKind.Ptr;
            if (viewed && !ShapeReturnCount(sig, ref shape))
            {
                shape.Refusal = ReasonSequence;
            }

            ShapeViewCounts(sig, ref shape);
            for (int i = 0; i < count; i++)
            {
                ParamShape item = shape.Params[i];
                string? reason = ShapeParam(sig, i, key, ref item, ref shape);
                shape.Params[i] = item;
                if (reason is not null && shape.Refusal.Length == 0)
                {
                    shape.Refusal = reason;
                }
            }

            if (viewed && shape.Refusal.Length == 0 && shape.Params[shape.ReturnCount].Role is not (ParamRole.Plain or ParamRole.ReturnCount))
            {
                shape.Refusal = ReasonSequence;
            }

            List<ParamShape> parameters = shape.Params;
            if (shape.Refusal.Length == 0 && parameters.Exists(item => item.View && parameters[item.Count].Role is not (ParamRole.Plain or ParamRole.ReturnCount)))
            {
                shape.Refusal = ReasonSequence;
            }
        }

        private void ShapeViewCounts(Sig sig, ref FunctionShape shape)
        {
            for (int i = 0; i < sig.Count; i++)
            {
                if (ViewElement(sig.Sets[i], sig.Types[i]) is null)
                {
                    continue;
                }

                int count = Sibling(sig, sig.Sets[i].Argument("ann.sequence", "count"));
                if (count < 0 || module.Types[sig.Types[count].Index] is not { Kind: TypeKind.Ptr } node)
                {
                    continue;
                }

                if (!sig.Sets[count].Has(AnnotationOut) || sig.Sets[count].Has("ann.inout") || IsPointerLike(new TypeId(node.A)))
                {
                    Refuse(ref shape, ReasonSequence);
                    continue;
                }

                ParamShape item = shape.Params[count];
                item.Role = ParamRole.ReturnCount;
                shape.Params[count] = item;
            }
        }

        private bool ShapeReturnCount(Sig sig, ref FunctionShape shape)
        {
            AnnotationSet attributes = sig.Attributes;
            int count = Sibling(sig, attributes.Argument("ann.sequence", "count"));
            var element = new TypeId(module.Types[sig.Return.Index].A);
            if (count < 0 || attributes.Argument("ann.sequence", "written") is not null || attributes.Has("ann.owned") || attributes.Has("ann.text")
                || !IsViewElement(element, attributes) && ElementRefusal(element, false, true, attributes) is not null)
            {
                return false;
            }

            shape.ReturnCount = count;
            TypeNode node = module.Types[sig.Types[count].Index];
            AnnotationSet set = sig.Sets[count];
            if (node.Kind == TypeKind.Ptr)
            {
                if (!set.Has(AnnotationOut) || set.Has("ann.inout") || IsPointerLike(new TypeId(node.A)))
                {
                    return false;
                }

                ParamShape item = shape.Params[count];
                item.Role = ParamRole.ReturnCount;
                shape.Params[count] = item;
            }

            return true;
        }

        private void FindCallbacks(Sig sig, ref FunctionShape shape)
        {
            for (int i = 0; i < sig.Count; i++)
            {
                AnnotationSet set = sig.Sets[i];
                if (!set.Has("ann.context"))
                {
                    continue;
                }

                int tableParameter = Sibling(sig, set.Argument("ann.context", "callback"));
                if (tableParameter >= 0 && TableOfPointer(sig.Types[tableParameter]) is var contextTable and >= 0 && analysis.Tables[contextTable].Form == TableForm.Context)
                {
                    ParamShape contextItem = shape.Params[i];
                    contextItem.Role = ParamRole.TableContext;
                    contextItem.Callback = tableParameter;
                    shape.Params[i] = contextItem;
                    ParamShape tableItem = shape.Params[tableParameter];
                    tableItem.Role = ParamRole.Table;
                    tableItem.Table = contextTable;
                    tableItem.Context = i;
                    shape.Params[tableParameter] = tableItem;
                    continue;
                }

                CallbackScope? scope = set.Word("ann.context", "scope") switch
                {
                    ScopeCall => CallbackScope.Call,
                    ScopeOwner => CallbackScope.Owner,
                    ScopeKept when set.Has("ann.kept") => CallbackScope.Kept,
                    ScopeOnce => CallbackScope.Once,
                    ScopeCopied => CallbackScope.Copied,
                    ScopeReplaced => CallbackScope.Replaced,
                    _ => null,
                };
                int size = Sibling(sig, set.Argument("ann.context", "size"));
                if (scope is null || scope == CallbackScope.Copied && size < 0)
                {
                    Refuse(ref shape, ReasonContext);
                    continue;
                }

                List<int> callbacks = ContextCallbacks(sig, set);
                if (callbacks.Count == 0 || set.Integer("ann.context", "index") is not { } index)
                {
                    continue;
                }

                int last = set.Argument("ann.context", "last") is { } named
                    ? Sibling(sig, named)
                    : callbacks[0];
                if (!callbacks.Contains(last))
                {
                    continue;
                }

                ParamShape context = shape.Params[i];
                context.Role = ParamRole.Context;
                context.Callback = last;
                shape.Params[i] = context;
                if (scope == CallbackScope.Copied)
                {
                    ParamShape sized = shape.Params[size];
                    sized.Role = ParamRole.ContextSize;
                    sized.Callback = last;
                    shape.Params[size] = sized;
                }

                foreach (int callback in callbacks)
                {
                    AnnotationSet callbackSet = sig.Sets[callback];
                    ParamShape item = shape.Params[callback];
                    item.Role = ParamRole.Callback;
                    item.Context = i;
                    item.ContextIndex = (int)index;
                    item.Stop = callbackSet.Word("ann.stop", "when") ?? string.Empty;
                    item.Typedef = callbackSet.FirstUnnamedText(AnnotationSet.TypedefName) ?? string.Empty;
                    item.Annotated = callbackSet.Has(AnnotationSet.AnnotatedName);
                    item.Scope = scope.Value;
                    if (scope == CallbackScope.Kept)
                    {
                        int key = Sibling(sig, set.Argument("ann.kept", "key"));
                        if (key < 0 || set.FunctionArgument("ann.kept", "release") is not { } release)
                        {
                            Refuse(ref shape, ReasonKept);
                            continue;
                        }

                        item.KeptRelease = module.Text(module.Functions[release.Index].Key);
                        item.KeptKey = key;
                    }

                    shape.Params[callback] = item;
                }
            }
        }

        private List<int> ContextCallbacks(Sig sig, AnnotationSet set)
        {
            var callbacks = new List<int>();
            foreach (ConstNode named in set.Arguments("ann.context", "callback"))
            {
                int callback = Sibling(sig, named);
                if (callback < 0 || module.Types[sig.Types[callback].Index].Kind != TypeKind.Fn)
                {
                    return [];
                }

                callbacks.Add(callback);
            }

            return callbacks;
        }

        private string? ShapeCallback(Sig owner, int index, ref ParamShape item, FunctionShape function)
        {
            SigNode sig = module.Sigs[module.Types[owner.Types[index].Index].A];
            int[] parameters = module.TypeLists[sig.Params.Index];
            item.CallbackParams = [];
            if (item.ContextIndex < 0 || item.ContextIndex >= parameters.Length || IsPointerLike(sig.Return))
            {
                return ReasonRawPointer;
            }

            for (int i = 0; i < parameters.Length; i++)
            {
                item.CallbackParams.Add(new CallbackParamShape { Count = ParamShape.None, Table = ParamShape.None, Owner = ParamShape.None });
            }

            for (int i = 0; i < parameters.Length; i++)
            {
                TypeId type = SigParam.Decode(parameters[i]).Type;
                TypeNode node = module.Types[type.Index];
                CallbackParamShape shape = item.CallbackParams[i];
                AnnotationSet set = CallbackSet(owner, index, i);
                shape.Name = set.Word("ann.name", "value");
                if (i == item.ContextIndex)
                {
                    if (node.Kind != TypeKind.Ptr)
                    {
                        return ReasonRawPointer;
                    }

                    shape.Role = CallbackParamRole.Context;
                }
                else if (set.Has("ann.sequence") && node.Kind == TypeKind.Ptr && (IsViewElement(new TypeId(node.A), set) || ViewElement(set, type) is not null))
                {
                    return ReasonSequence;
                }
                else if (set.Has("ann.out") && set.Has("ann.text") && node.Kind == TypeKind.Ptr && module.Types[node.A].Kind == TypeKind.Ptr)
                {
                    return ReasonText;
                }
                else if (set.Has("ann.text") && set.Integer("ann.text", "depth") == 1 && set.Integer("ann.sequence", "count") is { } count && count >= 0 && count < parameters.Length && count != i && count != item.ContextIndex && node.Kind == TypeKind.Ptr && module.Types[node.A].Kind == TypeKind.Ptr && !IsPointerLike(SigParam.Decode(parameters[(int)count]).Type))
                {
                    shape.Role = CallbackParamRole.TextSpan;
                    shape.Count = (int)count;
                    shape.ConstPointee = module.Types[node.A].Flags.HasFlag(TypeFlags.Const) || node.Flags.HasFlag(TypeFlags.Const);
                    CallbackParamShape counter = item.CallbackParams[(int)count];
                    counter.Role = CallbackParamRole.Count;
                    item.CallbackParams[(int)count] = counter;
                }
                else if (set.Has("ann.out") && set.Has("ann.owned"))
                {
                    if (ShapeCallbackOwned(set, node, ref shape, function) is { } refusal)
                    {
                        return refusal;
                    }
                }
                else if (set.Has("ann.out"))
                {
                    if (!ShapeCallbackOut(set, node, ref shape))
                    {
                        return ReasonRawPointer;
                    }
                }
                else if (set.Has("ann.sequence") && !set.Has("ann.text") && node.Kind == TypeKind.Ptr)
                {
                    int element = TableElement(new TypeId(node.A));
                    int counted = CallbackCount(set, node, parameters, item.ContextIndex, i, element >= 0);
                    if (counted < 0)
                    {
                        return ReasonRawPointer;
                    }

                    shape.Role = CallbackParamRole.Sequence;
                    shape.Table = element;
                    shape.Count = counted;
                    shape.ConstPointee = module.Types[node.A].Flags.HasFlag(TypeFlags.Const) || node.Flags.HasFlag(TypeFlags.Const);
                    CallbackParamShape counter = item.CallbackParams[counted];
                    counter.Role = CallbackParamRole.Count;
                    item.CallbackParams[counted] = counter;
                }
                else if (set.Has("ann.typed") && IsTypedTable(set) && node.Kind == TypeKind.Ptr && module.Types[node.A].Kind == TypeKind.Void)
                {
                    shape.Role = CallbackParamRole.TypedTable;
                    shape.Optional = set.Has("ann.optional");
                }
                else if (set.Has("ann.typed") && !IsTypedTable(set) && node.Kind == TypeKind.Ptr && module.Types[node.A].Kind == TypeKind.Void)
                {
                    shape.Role = CallbackParamRole.Typed;
                    shape.ConstPointee = module.Types[node.A].Flags.HasFlag(TypeFlags.Const) || node.Flags.HasFlag(TypeFlags.Const);
                    shape.Optional = set.Has("ann.optional");
                }
                else if (!set.Has("ann.sequence") && HandedHandle(type, set) is var handle and >= 0)
                {
                    shape.Role = CallbackParamRole.Handle;
                    shape.Owner = handle;
                    shape.Optional = set.Has("ann.optional");
                }
                else if (!set.Has("ann.sequence") && CallbackTable(type) is var held and >= 0)
                {
                    shape.Role = CallbackParamRole.Table;
                    shape.Table = held;
                    shape.Optional = set.Has("ann.optional");
                }
                else if (set.Has("ann.text") && !set.Has("ann.sequence") && (set.Integer("ann.text", "depth") ?? 0) == 0 && node.Kind == TypeKind.Ptr && IsCharacter(module.Types[node.A].Kind))
                {
                    shape.Role = CallbackParamRole.Text;
                    shape.Optional = set.Has("ann.optional");
                }
                else if (node.Kind == TypeKind.Ptr && module.Types[node.A].Kind == TypeKind.Struct && !set.Has("ann.optional") && !set.Has("ann.text") && !set.Has("ann.sequence") && !IsOwnedPointer(type) && TableOfPointer(type) < 0)
                {
                    shape.Role = CallbackParamRole.StructRef;
                    shape.ConstPointee = module.Types[node.A].Flags.HasFlag(TypeFlags.Const) || node.Flags.HasFlag(TypeFlags.Const);
                }
                else if (IsPointerLike(type))
                {
                    return ReasonRawPointer;
                }

                if (item.CallbackParams[i].Role != CallbackParamRole.Count || shape.Role != CallbackParamRole.Plain)
                {
                    item.CallbackParams[i] = shape;
                }
            }

            return null;
        }

        private int CallbackTable(TypeId type) =>
            TableOfPointer(type) is var table and >= 0 && analysis.Tables[table].Form != TableForm.Context ? table : ParamShape.None;

        private bool ShapeCallbackOut(AnnotationSet set, TypeNode node, ref CallbackParamShape shape)
        {
            if (node.Kind != TypeKind.Ptr || set.Has("ann.sequence") || set.Has("ann.owned") || set.Has("ann.typed") || set.Has("ann.text"))
            {
                return false;
            }

            var pointee = new TypeId(node.A);
            shape.Role = CallbackParamRole.Out;
            shape.Optional = set.Has("ann.optional");
            shape.Table = CallbackTable(pointee);
            shape.Owner = HandedHandle(pointee, set);
            shape.Pointer = shape.Table < 0 && shape.Owner < 0 && IsBorrowedStruct(set, pointee);
            return shape.Table >= 0 || shape.Owner >= 0 || shape.Pointer || (ElementRefusal(pointee, false) is null && module.Types[pointee.Index].Kind != TypeKind.Array);
        }

        private int TableElement(TypeId element) =>
            module.Types[element.Index].Kind == TypeKind.Ptr && TableOfPointer(element) is var table and >= 0 && analysis.Tables[table].Form is TableForm.Self or TableForm.Object
                ? table
                : ParamShape.None;

        private string? ShapeCallbackOwned(AnnotationSet set, TypeNode node, ref CallbackParamShape shape, FunctionShape function)
        {
            if (node.Kind != TypeKind.Ptr || set.Has("ann.sequence") || set.Has("ann.text"))
            {
                return ReasonRawPointer;
            }

            shape.Role = CallbackParamRole.Out;
            shape.Owned = true;
            shape.Optional = set.Has("ann.optional");
            shape.Owner = OwnerHandedBy(set, new TypeId(node.A), function.Key);
            return shape.Owner < 0 ? ReasonRawPointer : EndsAs(set, shape.Owner, function) ? null : ReasonOwned;
        }

        private int CallbackCount(AnnotationSet set, TypeNode node, int[] parameters, int context, int sequence, bool ofTables)
        {
            if (set.Integer("ann.sequence", "count") is not { } count || count < 0 || count >= parameters.Length || count == sequence || count == context
                || set.Argument("ann.sequence", "written") is not null || set.Has("ann.owned")
                || IsPointerLike(SigParam.Decode(parameters[(int)count]).Type)
                || !ofTables && ElementRefusal(new TypeId(node.A), false, true, set) is not null || module.Types[node.A].Kind is TypeKind.Array or TypeKind.Opaque)
            {
                return ParamShape.None;
            }

            return (int)count;
        }

        private static bool IsCharacter(TypeKind kind) =>
            kind is TypeKind.CChar or TypeKind.U8 or TypeKind.I8 or TypeKind.CUChar or TypeKind.CSChar;

        private bool IsPointerLike(TypeId type) =>
            module.Types[type.Index].Kind is TypeKind.Ptr or TypeKind.Fn or TypeKind.Array;

        private string? ShapeParam(Sig sig, int index, string key, ref ParamShape item, ref FunctionShape shape)
        {
            string? reason = ShapeParamCore(sig, index, key, ref item, ref shape);
            if (reason is ReasonRawPointer or ReasonSize && item.Role is ParamRole.Plain or ParamRole.Out or ParamRole.InOut or ParamRole.Text && sig.Sets[index].Argument("ann.default", "value") is { } value)
            {
                item.Role = ParamRole.Dropped;
                item.Default = value;
                return null;
            }

            return reason;
        }

        private string? ShapeParamCore(Sig function, int index, string key, ref ParamShape item, ref FunctionShape shape)
        {
            AnnotationSet set = function.Sets[index];
            TypeId parameterType = function.Types[index];
            TypeNode type = module.Types[parameterType.Index];
            item.Optional = set.Has("ann.optional");
            item.Output = set.Has(AnnotationOut) && type.Kind == TypeKind.Ptr;
            if (item.Role is ParamRole.Count or ParamRole.Written or ParamRole.ReturnCount && index != shape.EnumerateItems)
            {
                return null;
            }

            item.Consumes = set.Has("ann.consumes");
            if (item.Consumes && analysis.HandleOf(parameterType) >= 0)
            {
                return ReasonConsumes;
            }

            if (item.Role is ParamRole.Table or ParamRole.TableContext or ParamRole.Object)
            {
                return null;
            }

            if (index == shape.EnumerateCount && type.Kind == TypeKind.Ptr)
            {
                item.Role = ParamRole.Count;
                return null;
            }

            if (index == shape.EnumerateItems && type.Kind == TypeKind.Ptr)
            {
                item.Role = ParamRole.Sequence;
                item.ConstPointee = false;
                if (analysis.HoldsSize(new TypeId(type.A)))
                {
                    return ReasonSize;
                }

                return analysis.ElementHandleOf(new TypeId(type.A)) >= 0 ? null : ElementRefusal(new TypeId(type.A), false);
            }

            item.ConstPointee = type.Kind == TypeKind.Ptr && module.Types[type.A].Flags.HasFlag(TypeFlags.Const) || type.Kind == TypeKind.Ptr && type.Flags.HasFlag(TypeFlags.Const);
            if (set.Has("ann.lent"))
            {
                item.Lent = true;
                item.LentUntil = Sibling(function, set.Argument("ann.lent", "until"));
            }

            if (set.Has("ann.kept") && !item.Lent && !(item.Role == ParamRole.Context && set.Word("ann.context", "scope") == ScopeKept))
            {
                return ReasonKept;
            }

            if (set.Has("ann.context") && item.Role != ParamRole.Context && set.Word("ann.context", "scope") != ScopeCall)
            {
                return ReasonContext;
            }

            if (item.Role is ParamRole.Context or ParamRole.ContextSize)
            {
                return null;
            }

            if (item.Role == ParamRole.Callback)
            {
                return ShapeCallback(function, index, ref item, shape);
            }

            if (type.Kind == TypeKind.Fn || set.Has("ann.context"))
            {
                return ReasonRawPointer;
            }

            if (set.Has("ann.typed") && !set.Has(AnnotationOut) && type.Kind == TypeKind.Ptr && module.Types[type.A].Kind == TypeKind.Void)
            {
                item.Role = IsTypedTable(set) ? ParamRole.TypedTable : ParamRole.Typed;
                return null;
            }

            if (!function.Slot && shape.Receiver == FunctionShape.None && !shape.Release && !options.Free.Contains(key) && !set.Has(AnnotationOut) && OwnerOfPointer(parameterType) is var receiver && receiver >= 0 && !analysis.Owners[receiver].ValueOwner)
            {
                shape.Receiver = receiver;
                item.Role = ParamRole.Receiver;
                item.Owner = receiver;
                item.Optional = set.Has("ann.optional");
                return null;
            }

            if (ViewElement(set, parameterType) is not null)
            {
                item.Role = ParamRole.Out;
                item.View = true;
                item.Always = set.Word("ann.out", "when") == "always";
                item.Count = Sibling(function, set.Argument("ann.sequence", "count"));
                return item.Count < 0 || set.Argument("ann.sequence", "written") is not null ? ReasonSequence : null;
            }

            if (set.Has("ann.sequence") && type.Kind == TypeKind.Ptr)
            {
                if (IsViewElement(new TypeId(type.A), set))
                {
                    return ReasonSequence;
                }

                if (analysis.HoldsSize(new TypeId(type.A)))
                {
                    return ReasonSize;
                }

                int count = Sibling(function, set.Argument("ann.sequence", "count"));
                int written = Sibling(function, set.Argument("ann.sequence", "written"));
                if (count < 0)
                {
                    return ReasonRawPointer;
                }

                bool textArray = set.Has("ann.text") && set.Integer("ann.text", "depth") == TextPointerDepth;
                item.Role = textArray ? ParamRole.TextArray : set.Has("ann.text") ? ParamRole.TextSequence : ParamRole.Sequence;
                item.Count = count;
                item.Written = written;
                ParamShape counter = shape.Params[count];
                counter.Role = ParamRole.Count;
                shape.Params[count] = counter;
                if (written >= 0)
                {
                    ParamShape writtenParam = shape.Params[written];
                    writtenParam.Role = ParamRole.Written;
                    shape.Params[written] = writtenParam;
                }

                if (!set.Has("ann.text") && TableElement(new TypeId(type.A)) is var element and >= 0)
                {
                    item.Role = ParamRole.TableSequence;
                    item.Table = element;
                    return written >= 0 || module.Types[function.Types[count].Index].Kind == TypeKind.Ptr ? ReasonSequence : null;
                }

                if (analysis.LentOf(new TypeId(type.A)) >= 0 && (item.Consumes || set.Has("ann.owned")))
                {
                    return ReasonRawPointer;
                }

                return textArray ? TextArrayRefusal(new TypeId(type.A)) : ElementRefusal(new TypeId(type.A), item.Role == ParamRole.TextSequence, true, set);
            }

            if (set.Has("ann.out") && type.Kind == TypeKind.Ptr)
            {
                item.Role = ParamRole.Out;
                item.Always = set.Word("ann.out", "when") == "always";
                if (IsTypedTable(set) && module.Types[type.A] is { Kind: TypeKind.Ptr } written && module.Types[written.A].Kind == TypeKind.Void)
                {
                    item.TypedTable = true;
                    return null;
                }

                if (set.Has("ann.typed") && !IsTypedTable(set) && module.Types[type.A] is { Kind: TypeKind.Ptr } chosen && module.Types[chosen.A].Kind == TypeKind.Void)
                {
                    item.TypedOut = true;
                    return null;
                }
                if (TableOfPointer(new TypeId(type.A)) is var outTable and >= 0 && analysis.Tables[outTable].Form != TableForm.Context)
                {
                    item.Table = outTable;
                    return null;
                }

                if (HandedHandle(new TypeId(type.A), set) is var borrowed and >= 0)
                {
                    item.Owner = borrowed;
                    return null;
                }

                if (set.Has("ann.owned"))
                {
                    item.Owner = OwnerHandedBy(set, new TypeId(type.A), shape.Key);
                    if (item.Owner >= 0)
                    {
                        item.OwnedOut = true;
                        return EndsAs(set, item.Owner, shape) ? null : ReasonOwned;
                    }

                    return ReasonRawPointer;
                }

                if (IsOutputText(set, new TypeId(type.A)))
                {
                    item.Text = true;
                    return null;
                }

                if (IsBorrowedStruct(set, new TypeId(type.A)))
                {
                    item.StructOut = true;
                    return null;
                }

                return ElementRefusal(new TypeId(type.A), false);
            }

            if (set.Has("ann.inout") && type.Kind == TypeKind.Ptr && IsOutputText(set, new TypeId(type.A)))
            {
                item.Role = ParamRole.TextInOut;
                return null;
            }

            if (set.Has("ann.inout") && type.Kind == TypeKind.Ptr)
            {
                item.Role = ParamRole.InOut;
                return analysis.HoldsSize(new TypeId(type.A)) ? ReasonSize : ElementRefusal(new TypeId(type.A), false);
            }

            if (set.Has("ann.text") && type.Kind == TypeKind.Ptr)
            {
                item.Role = ParamRole.Text;
                return set.Integer("ann.text", "depth") is { } depth && depth > 0 ? ReasonRawPointer : null;
            }

            item.Bool = set.Has("ann.bool");
            if (set.TypeArgument("ann.enum", "type") is { } enumType)
            {
                item.EnumKey = EnumKeyOf(enumType);
            }
            else if (set.TypeArgument("ann.flags", "type") is { } flagsType)
            {
                item.EnumKey = EnumKeyOf(flagsType);
                item.EnumFlags = true;
            }

            item.Default = set.Argument("ann.default", "value");
            if (type.Kind == TypeKind.Ptr)
            {
                int owner = OwnerTaken(parameterType, shape.Key);
                if (owner >= 0)
                {
                    item.Owner = owner;
                    return null;
                }

                if (IsOwnedPointer(parameterType))
                {
                    return ReasonRawPointer;
                }

                if (TableOfPointer(parameterType) is var table and >= 0 && analysis.Tables[table].Form != TableForm.Context)
                {
                    item.Role = ParamRole.Table;
                    item.Table = table;
                    return null;
                }

                if (analysis.HoldsSize(new TypeId(type.A)))
                {
                    if (!item.ConstPointee || !analysis.FillsSize(new TypeId(type.A)))
                    {
                        return ReasonSize;
                    }

                    item.Sized = true;
                }

                if (item.ConstPointee && module.Types[type.A].Kind == TypeKind.Struct)
                {
                    var tagged = new AnnotationSet(module, module.Structs[module.Types[type.A].A].Attributes);
                    if (tagged.Has("ann.tag"))
                    {
                        if (tagged.Argument("ann.tag", "value") is not { Kind: ConstKind.Int } tag || tagged.Word("ann.chain", "tag") is not { } field)
                        {
                            return ReasonTag;
                        }

                        item.Role = ParamRole.Tagged;
                        item.TagField = field;
                        item.TagValue = tag.Value;
                        return null;
                    }

                    if (!tagged.Has("ann.table"))
                    {
                        item.Role = item.Optional ? ParamRole.OptionalRef : ParamRole.ConstRef;
                        return null;
                    }
                }

                return ReasonRawPointer;
            }

            if (type.Kind == TypeKind.Struct && analysis.HoldsSize(parameterType))
            {
                if (!analysis.FillsSize(parameterType))
                {
                    return ReasonSize;
                }

                item.Sized = true;
            }

            return null;
        }

        private int HandedHandle(TypeId pointer, AnnotationSet set)
        {
            int handle = analysis.HandleOf(pointer);
            return handle >= 0 || !set.Has("ann.borrowed") ? handle : analysis.LentOf(pointer);
        }

        private bool IsBorrowedStruct(AnnotationSet set, TypeId pointee) =>
            set.Has("ann.borrowed") && module.Types[pointee.Index].Kind == TypeKind.Ptr && IsViewedStruct(pointee, set);

        private bool IsOutputText(AnnotationSet set, TypeId pointee) =>
            set.Has("ann.text") && (set.Integer("ann.text", "depth") ?? 0) == 0
                && module.Types[pointee.Index] is { Kind: TypeKind.Ptr } text && IsCharacter(module.Types[text.A].Kind);

        private static bool IsTypedTable(AnnotationSet set) => set.FirstUnnamedText("ann.typed") == TypedTableWord;

        private string? TextArrayRefusal(TypeId element)
        {
            TypeNode node = module.Types[element.Index];
            return node.Kind == TypeKind.Ptr && IsCharacter(module.Types[node.A].Kind) ? null : ReasonRawPointer;
        }

        private bool IsAddress(AnnotationSet set, TypeId pointer) =>
            set.Has("ann.borrowed") && !set.Has("ann.typed") && module.Types[pointer.Index] is { Kind: TypeKind.Ptr } node && module.Types[node.A].Kind == TypeKind.Void;

        private string? ElementRefusal(TypeId element, bool text, bool sequence = false, AnnotationSet? set = null)
        {
            TypeNode node = module.Types[element.Index];
            if (text && node.Kind is TypeKind.CChar or TypeKind.U8 or TypeKind.I8 or TypeKind.CUChar or TypeKind.CSChar)
            {
                return null;
            }

            if (node.Kind == TypeKind.Void)
            {
                return sequence ? null : ReasonRawPointer;
            }

            if (sequence && (analysis.ElementHandleOf(element) >= 0 || set is { } annotations && IsAddress(annotations, element)))
            {
                return null;
            }

            return node.Kind is TypeKind.Ptr or TypeKind.Fn ? ReasonRawPointer : null;
        }

        private string EnumKeyOf(TypeId type)
        {
            TypeNode node = module.Types[type.Index];
            return node.Kind == TypeKind.Enum ? module.Text(module.Enums[node.A].Key) : string.Empty;
        }

        private int Sibling(Sig function, ConstNode? argument)
        {
            if (argument is not { } node)
            {
                return ParamShape.None;
            }

            if (node.Kind == ConstKind.Int)
            {
                return (int)node.Value < function.Count ? (int)node.Value : ParamShape.None;
            }

            if (node.Kind != ConstKind.Bytes)
            {
                return ParamShape.None;
            }

            string name = System.Text.Encoding.UTF8.GetString(module.Bytes[node.Bytes.Index]);
            for (int i = 0; i < function.Count; i++)
            {
                if (function.Names[i] == name || function.Slot && name == "p" + i.ToString(CultureInfo.InvariantCulture))
                {
                    return i;
                }
            }

            return ParamShape.None;
        }

        private void ShapeReturn(Sig function, ref FunctionShape shape)
        {
            AnnotationSet attributes = function.Attributes;
            TypeNode type = module.Types[function.Return.Index];
            shape.ReturnOptional = !function.Slot && attributes.Has("ann.optional");
            int status = StatusOf(function.Return, attributes, ref shape);
            if (status >= 0)
            {
                shape.Return = ReturnRole.Status;
                shape.Status = status;
                return;
            }

            if (type.Kind == TypeKind.Void || type.Kind == TypeKind.NoReturn)
            {
                shape.Return = ReturnRole.Void;
                return;
            }

            if (type.Kind == TypeKind.Ptr && attributes.Has("ann.sequence"))
            {
                var element = new TypeId(type.A);
                bool view = IsViewElement(element, attributes);
                shape.Return = view ? ReturnRole.View : ReturnRole.Sequence;
                shape.ReturnConst = IsConstPointee(view ? module.Types[element.Index] : type);
                return;
            }

            if (type.Kind == TypeKind.Ptr)
            {
                int owner = attributes.Has("ann.owned") ? OwnerHandedBy(attributes, function.Return, shape.Key) : HandedHandle(function.Return, attributes);
                if (owner >= 0 && !EndsAs(attributes, owner, shape))
                {
                    Refuse(ref shape, ReasonOwned);
                    return;
                }

                if (owner >= 0)
                {
                    shape.Return = ReturnRole.Owned;
                    shape.ReturnOwner = owner;
                    return;
                }

                if (TableOfPointer(function.Return) is var returnedTable and >= 0 && analysis.Tables[returnedTable].Form != TableForm.Context)
                {
                    shape.Return = ReturnRole.Table;
                    shape.ReturnTable = returnedTable;
                    return;
                }

                if (attributes.Has("ann.text"))
                {
                    shape.Return = ReturnRole.Text;
                    return;
                }

                if (attributes.Has("ann.typed") && module.Types[type.A].Kind == TypeKind.Void)
                {
                    shape.Return = IsTypedTable(attributes) ? ReturnRole.TypedTable : ReturnRole.Typed;
                    return;
                }

                if (IsViewedStruct(function.Return, attributes))
                {
                    shape.Return = ReturnRole.Ref;
                    shape.ReturnConst = IsConstPointee(type);
                    return;
                }

                Refuse(ref shape, ReasonRawPointer);
                return;
            }

            if (type.Kind is TypeKind.Fn)
            {
                Refuse(ref shape, ReasonRawPointer);
                return;
            }

            if (attributes.Has("ann.bool"))
            {
                shape.Return = ReturnRole.Bool;
                return;
            }

            if (attributes.TypeArgument("ann.enum", "type") is { } enumType)
            {
                shape.Return = ReturnRole.Enum;
                shape.ReturnEnumKey = EnumKeyOf(enumType);
                return;
            }

            if (attributes.TypeArgument("ann.flags", "type") is { } flagsType)
            {
                shape.Return = ReturnRole.Enum;
                shape.ReturnEnumKey = EnumKeyOf(flagsType);
                shape.ReturnEnumFlags = true;
                return;
            }

            shape.Return = ReturnRole.Plain;
        }

        private bool IsViewedStruct(TypeId pointer, AnnotationSet attributes)
        {
            TypeNode node = module.Types[pointer.Index];
            if (module.Types[node.A].Kind != TypeKind.Struct || IsOwnedPointer(pointer) || attributes.Has("ann.sequence") || attributes.Has("ann.owned"))
            {
                return false;
            }

            StructDecl pointee = module.Structs[module.Types[node.A].A];
            return analysis.TableOf(module.Text(pointee.Key)) < 0 && !new AnnotationSet(module, pointee.Attributes).Has("ann.table");
        }

        private bool IsConstPointee(TypeNode pointer) =>
            module.Types[pointer.A].Flags.HasFlag(TypeFlags.Const) || pointer.Flags.HasFlag(TypeFlags.Const);

        private static void Refuse(ref FunctionShape shape, string reason)
        {
            if (shape.Refusal.Length == 0)
            {
                shape.Refusal = reason;
            }
        }

        private bool TryStatusSource(TypeId returnType, AnnotationSet attributes, out AnnotationSet source, out string key, out bool fromEnum, out TypeId underlying)
        {
            source = attributes;
            key = string.Empty;
            fromEnum = false;
            underlying = default;
            if (!attributes.Has("ann.status"))
            {
                TypeNode returned = module.Types[returnType.Index];
                if (returned.Kind != TypeKind.Enum)
                {
                    return false;
                }

                source = new AnnotationSet(module, module.Enums[returned.A].Attributes);
                if (!source.Has("ann.status"))
                {
                    return false;
                }
            }

            if (source.TypeArgument("ann.status", "type") is { } enumType && module.Types[enumType.Index].Kind == TypeKind.Enum)
            {
                EnumDecl declaration = module.Enums[module.Types[enumType.Index].A];
                key = module.Text(declaration.Key);
                fromEnum = true;
                underlying = declaration.Underlying;
            }
            else if (source.Word("ann.status", "type") is { } prefix)
            {
                key = prefix;
            }
            else
            {
                return false;
            }

            return true;
        }

        private int StatusOf(TypeId returnType, AnnotationSet attributes, ref FunctionShape shape)
        {
            if (!TryStatusSource(returnType, attributes, out AnnotationSet source, out string key, out bool fromEnum, out TypeId underlying))
            {
                return FunctionShape.None;
            }

            string underlyingC = "int";
            int index = -1;
            for (int i = 0; i < analysis.StatusTypes.Count; i++)
            {
                if (analysis.StatusTypes[i].Key == key && analysis.StatusTypes[i].FromEnum == fromEnum)
                {
                    index = i;
                }
            }

            if (index < 0)
            {
                index = analysis.StatusTypes.Count;
                analysis.StatusTypes.Add(new StatusType
                {
                    Key = key,
                    FromEnum = fromEnum,
                    Underlying = underlying,
                    UnderlyingCType = underlyingC,
                    Members = [],
                });
                _successes.Add([]);
                _nonNegative.Add(false);
            }

            StatusType status = analysis.StatusTypes[index];
            if (source.Integer("ann.status", "mask") is { } mask)
            {
                status.HasMask = true;
                status.Mask = mask;
            }

            analysis.StatusTypes[index] = status;
            shape.Successes = [];
            foreach (ConstNode success in source.Arguments("ann.status", "success"))
            {
                if (success.Kind == ConstKind.Bytes)
                {
                    string word = System.Text.Encoding.UTF8.GetString(module.Bytes[success.Bytes.Index]);
                    if (word == SuccessZero)
                    {
                        _successes[index].Add(0);
                        shape.Successes.Add(0);
                    }
                    else if (word == SuccessNonNegative)
                    {
                        _nonNegative[index] = true;
                        shape.StatusNonNegative = true;
                    }
                }
                else if (success.Kind == ConstKind.Int)
                {
                    _successes[index].Add(success.Value);
                    shape.Successes.Add(success.Value);
                }
            }

            return index;
        }

        private void FinishStatusTypes()
        {
            for (int index = 0; index < analysis.StatusTypes.Count; index++)
            {
                StatusType status = analysis.StatusTypes[index];
                List<(string CName, Int128 Value, string Name)> members = StatusValues(status.Key, status.FromEnum);
                if (status.FromEnum)
                {
                    status.Name = analysis.TypeName(status.Key);
                }
                else
                {
                    foreach ((string cName, _, _) in members)
                    {
                        status.UnderlyingCType = _constants.First(constant => constant.Name == cName).CType;
                    }

                    status.Name = analysis.Namespace + "Status";
                }

                members.Sort((a, b) => a.Value != b.Value ? a.Value.CompareTo(b.Value) : string.CompareOrdinal(a.CName, b.CName));
                status.ErrorName = status.Name + "Error";
                foreach ((string cName, Int128 value, string name) in members)
                {
                    Int128 matched = status.HasMask ? value & status.Mask : value;
                    if (matched != value)
                    {
                        continue;
                    }

                    bool success = _successes[index].Contains(matched) || (_nonNegative[index] && matched >= 0);
                    status.Members.Add(new StatusMember(cName, name, value, success));
                }

                analysis.StatusTypes[index] = status;
            }
        }

        private List<(string CName, Int128 Value, string Name)> StatusValues(string key, bool fromEnum)
        {
            var members = new List<(string CName, Int128 Value, string Name)>();
            if (fromEnum)
            {
                EnumDecl declaration = module.Enums[module.EnumsByKey[key].Index];
                for (int i = 0; i < declaration.Members.Count; i++)
                {
                    EnumMember member = module.EnumMembers[declaration.Members.Start + i];
                    string cName = module.Text(member.Name);
                    members.Add((cName, member.Value, analysis.MemberName(key, cName)));
                }
            }
            else
            {
                foreach (ProjectionConstant constant in _constants)
                {
                    if (constant.Name.StartsWith(key, StringComparison.Ordinal))
                    {
                        members.Add((constant.Name, constant.Value, analysis.ConstantName(constant.Name)));
                    }
                }
            }

            return members;
        }

        private void FindExports()
        {
            foreach (FunctionShape shape in analysis.Functions)
            {
                FunctionShape export = shape with { Receiver = FunctionShape.None, Params = [.. shape.Params.Select(AsExported)] };
                OverBytes(export.Params);
                export.ReturnBytes = export.Return == ReturnRole.Typed;
                export.Refusal = shape.Refusal.Length > 0 ? shape.Refusal : ReverseRefusal(export, string.Empty, string.Empty);
                analysis.Exports.Add(export);
            }
        }

        private static ParamShape AsExported(ParamShape item)
        {
            if (item.Role == ParamRole.Receiver)
            {
                item.Role = ParamRole.Plain;
                item.FailsWhenNull = item.Optional;
                item.Optional = false;
            }

            return item;
        }

        private void FindCallbackStatuses()
        {
            IEnumerable<FunctionShape> slots = analysis.Tables.SelectMany(table => table.Slots)
                .Concat(analysis.StructMethods.SelectMany(set => set.Methods))
                .Select(slot => slot.Shape);
            foreach (FunctionShape shape in analysis.Functions.Concat(slots))
            {
                for (int i = 0; i < (shape.Params?.Count ?? 0); i++)
                {
                    ParamShape item = shape.Params![i];
                    if (item.Role != ParamRole.Callback)
                    {
                        continue;
                    }

                    SigNode sig = module.Sigs[module.Types[item.Type.Index].A];
                    var none = new AnnotationSet(module, IdRange.Empty);
                    if (TryStatusSource(sig.Return, none, out AnnotationSet source, out string key, out bool fromEnum, out _))
                    {
                        item.Status = CallbackStatusOf(source, key, fromEnum);
                        shape.Params[i] = item;
                    }
                }
            }
        }

        private CallbackStatus CallbackStatusOf(AnnotationSet source, string key, bool fromEnum)
        {
            var successes = new List<Int128>();
            foreach (ConstNode success in source.Arguments("ann.status", "success"))
            {
                if (success.Kind == ConstKind.Int)
                {
                    successes.Add(success.Value);
                }
                else if (success.Kind == ConstKind.Bytes && System.Text.Encoding.UTF8.GetString(module.Bytes[success.Bytes.Index]) == SuccessZero)
                {
                    successes.Add(0);
                }
            }

            bool nonNegative = NonNegative(source);
            Int128? mask = source.Integer("ann.status", "mask");
            foreach (StatusType status in analysis.StatusTypes)
            {
                if (status.Key == key && status.FromEnum == fromEnum)
                {
                    return new CallbackStatus(status.FirstError(status.Members.Count == 0 && nonNegative), successes, nonNegative, mask);
                }
            }

            var declared = new StatusType
            {
                Members = [.. StatusValues(key, fromEnum)
                    .Where(member => mask is not { } bits || (member.Value & bits) == member.Value)
                    .OrderBy(member => member.Value).ThenBy(member => member.CName, StringComparer.Ordinal)
                    .Select(member => new StatusMember(member.CName, member.Name, member.Value, successes.Contains(member.Value) || (nonNegative && member.Value >= 0)))],
            };
            return new CallbackStatus(declared.FirstError(nonNegative), successes, nonNegative, mask);
        }

        private bool NonNegative(AnnotationSet source) =>
            source.Arguments("ann.status", "success").Any(success => success.Kind == ConstKind.Bytes && System.Text.Encoding.UTF8.GetString(module.Bytes[success.Bytes.Index]) == SuccessNonNegative);

        private void HoldCallbacks()
        {
            foreach (FunctionShape shape in analysis.Functions.Where(shape => shape.IsProjected && !shape.Release)
                .Concat(analysis.StructMethods.SelectMany(set => set.Methods).Select(slot => slot.Shape)))
            {
                Hold(shape);
            }
        }

        private void Hold(FunctionShape shape)
        {
            for (int i = 0; i < shape.Params.Count; i++)
            {
                ParamShape item = shape.Params[i];
                if (item.Role != ParamRole.Callback || item.Scope is not (CallbackScope.Owner or CallbackScope.Kept or CallbackScope.Replaced))
                {
                    continue;
                }

                item.Holder = item.Scope == CallbackScope.Kept ? KeyHolder(shape, shape.Params[item.KeptKey]) : OwnerHolder(shape, item.Scope);
                shape.Params[i] = item;
            }
        }

        private bool Ends(int owner) => owner >= 0 && !analysis.Owners[owner].IsHandle && !analysis.Owners[owner].ValueOwner;

        private int OwnerHolder(FunctionShape shape, CallbackScope scope)
        {
            foreach (ParamShape item in shape.Params)
            {
                if (item.Role == ParamRole.Receiver && Ends(shape.Receiver))
                {
                    return item.Index;
                }
            }

            if (scope == CallbackScope.Replaced)
            {
                return ParamShape.None;
            }

            if (shape.Return == ReturnRole.Owned && Ends(shape.ReturnOwner))
            {
                return ParamShape.Returned;
            }

            List<ParamShape> written = [.. shape.Params.Where(item => item.Role == ParamRole.Out && Ends(item.Owner))];
            return written.Count == 1 ? written[0].Index : ParamShape.None;
        }

        private int KeyHolder(FunctionShape shape, ParamShape key) => key.Role switch
        {
            ParamRole.Receiver when Ends(shape.Receiver) => key.Index,
            ParamRole.Out when Ends(key.Owner) => key.Index,
            ParamRole.Plain when Ends(key.Owner) && !key.Optional => key.Index,
            _ => ParamShape.None,
        };

        private void RefuseSkippedTypes()
        {
            for (int i = 0; i < analysis.Functions.Count; i++)
            {
                FunctionShape shape = analysis.Functions[i];
                if (!shape.IsProjected || shape.Release || UnavailableIn(shape) is not { } reason)
                {
                    continue;
                }

                shape.Refusal = reason;
                analysis.Functions[i] = shape;
            }
        }

        private string? UnavailableIn(FunctionShape shape)
        {
            FunctionDecl function = module.Functions[shape.Function.Index];
            string? reason = UnavailableIn(function.Return) ?? (shape.ReturnEnumKey.Length > 0 ? options.RefusalOf(shape.ReturnEnumKey) : null);
            if (reason is null && shape.Return == ReturnRole.Status && analysis.StatusTypes[shape.Status].FromEnum)
            {
                reason = options.RefusalOf(analysis.StatusTypes[shape.Status].Key);
            }

            foreach (ParamShape item in shape.Params)
            {
                reason ??= UnavailableIn(item.Type) ?? (item.EnumKey.Length > 0 ? options.RefusalOf(item.EnumKey) : null);
            }

            return reason;
        }

        private string? UnavailableIn(TypeId type)
        {
            TypeNode node = module.Types[type.Index];
            switch (node.Kind)
            {
                case TypeKind.Ptr or TypeKind.Array or TypeKind.Slice or TypeKind.Optional:
                    return UnavailableIn(new TypeId(node.A));
                case TypeKind.Enum:
                    return options.RefusalOf(module.Text(module.Enums[node.A].Key));
                case TypeKind.Struct:
                    return options.RefusalOf(module.Text(module.Structs[node.A].Key));
                case TypeKind.Opaque:
                    return options.RefusalOf(module.Text(module.Opaques[node.A].Key));
                default:
                    return null;
            }
        }

        private void RefuseDuplicates()
        {
            var seen = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < analysis.Functions.Count; i++)
            {
                FunctionShape shape = analysis.Functions[i];
                if (!shape.IsProjected || shape.Release)
                {
                    continue;
                }

                string signature = analysis.FunctionName(shape.Key) + "@" + shape.Receiver.ToString(CultureInfo.InvariantCulture) + "(";
                foreach (ParamShape item in shape.Params)
                {
                    if (item.Role is ParamRole.Receiver or ParamRole.Count or ParamRole.Written)
                    {
                        continue;
                    }

                    signature += item.Type.Index.ToString(CultureInfo.InvariantCulture) + ((int)item.Role).ToString(CultureInfo.InvariantCulture) + ",";
                }

                if (!seen.TryAdd(signature, shape.Key))
                {
                    shape.Refusal = ReasonDuplicate;
                    analysis.Functions[i] = shape;
                }
            }
        }
    }
}
