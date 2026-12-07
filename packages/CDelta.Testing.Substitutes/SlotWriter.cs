using Std;

namespace CDelta.Testing.Substitutes;

static class SlotWriter
{
    public static bool WriteTypes(ref StringBuilder text, string slot, MethodInfo method, int history, int rules)
    {
        var fields = new StringBuilder(Builtin.ComptimeAllocator);
        var returnType = new StringBuilder(Builtin.ComptimeAllocator);
        bool written = TypeNames.Write(ref returnType, method.ReturnType);
        foreach (var parameter in method.Parameters)
        {
            fields.Append("public ");
            written = written && TypeNames.Write(ref fields, parameter.Type);
            fields.Append($" {Text.FromUtf8(parameter.Name).Value};\n");
        }

        bool isVoid = method.ReturnType.Kind == TypeKind.Void;
        var block = new StringBuilder(Builtin.ComptimeAllocator);
        block.Append("public struct @SCall\n{\n@FIELDS}\n");
        block.Append(isVoid ? "public delegate void @SHandler(ref @SCall call);\n" : "public delegate @R @SHandler(ref @SCall call);\n");
        block.Append("public delegate bool @SMatcher(in @SCall call);\n");
        block.Append("public struct @SRule\n{\npublic bool HasMatcher;\npublic @SMatcher Matcher;\npublic int Kind;\n");
        block.Append(isVoid ? "" : "public @R Value;\npublic global::System.ReadOnlySpan<@R> Values;\npublic int Next;\n");
        block.Append("public @SHandler Handler;\n}\n");
        block.Append("[InlineArray(@RULES)]\npublic struct @SRules\n{\npublic @SRule Item;\n}\n");
        block.Append("[InlineArray(@HISTORY)]\npublic struct @SCalls\n{\npublic @SCall Item;\n}\n");
        block.Append("public struct @SWith\n{\npublic void* Owner;\npublic @SMatcher Matcher;\n");
        block.Append(isVoid ? "" : "public void Returns(@R value) => Unsafe.AsRef<@SWhen>(Owner).Add(new @SRule { HasMatcher = true, Matcher = Matcher, Kind = RuleKind.Returns, Value = value });\npublic void ReturnsSequence(global::System.ReadOnlySpan<@R> values) => Unsafe.AsRef<@SWhen>(Owner).Add(new @SRule { HasMatcher = true, Matcher = Matcher, Kind = RuleKind.Sequence, Values = values });\n");
        block.Append("public void Does(@SHandler handler) => Unsafe.AsRef<@SWhen>(Owner).Add(new @SRule { HasMatcher = true, Matcher = Matcher, Kind = RuleKind.Handler, Handler = handler });\n}\n");
        block.Append("public struct @SWhen\n{\npublic @SRules Rules;\npublic int Used;\n");
        block.Append("public void Add(in @SRule rule)\n{\nif (Used == @RULES) Failure.RulesFull(\"@S\"u8, @RULES);\nRules[Used] = rule;\nUsed++;\n}\n");
        block.Append(isVoid ? "" : "public void Returns(@R value) => Add(new @SRule { Kind = RuleKind.Returns, Value = value });\npublic void ReturnsSequence(global::System.ReadOnlySpan<@R> values) => Add(new @SRule { Kind = RuleKind.Sequence, Values = values });\n");
        block.Append("public void Does(@SHandler handler) => Add(new @SRule { Kind = RuleKind.Handler, Handler = handler });\n");
        block.Append("public @SWith With(@SMatcher matcher) => new @SWith { Owner = Unsafe.AsPointer(ref this), Matcher = matcher };\n}\n");
        block.Append("public struct @SReceived : IReceived\n{\npublic CallLog Log;\npublic @SCalls Calls;\npublic int Count;\npublic CallOrder Order;\n");
        block.Append("[UnscopedRef]\npublic ref @SCall this[int index] => ref Calls[Log.PositionOf(\"@S\"u8, index, @HISTORY)];\n");
        block.Append("public void Record(in @SCall call)\n{\nint position = Log.Record(@HISTORY);\nCalls[position] = call;\nCount = Log.Total;\nOrder = Log.Order(\"@S\"u8);\n}\n");
        block.Append("public @SCall Last([CallerLineNumber] int line = 0) => Calls[Log.LastPosition(\"@S\"u8, @HISTORY, line)];\n");
        block.Append("public void Times(int count, [CallerLineNumber] int line = 0) => Log.Times(\"@S\"u8, count, line);\n");
        block.Append("public void Never([CallerLineNumber] int line = 0) => Log.Never(\"@S\"u8, line);\n");
        block.Append("public void AtLeast(int count, [CallerLineNumber] int line = 0) => Log.AtLeast(\"@S\"u8, count, line);\n");
        block.Append("public void SameAs<TOther>(in TOther other, [CallerLineNumber] int line = 0) where TOther : IReceived => Log.SameAs(\"@S\"u8, other.Slot(), other.Counts(), line);\n");
        block.Append("public readonly global::System.ReadOnlySpan<byte> Slot() => \"@S\"u8;\npublic readonly CallLog Counts() => Log;\n");
        block.Append("public @SReceivedWith With(@SMatcher matcher) => new @SReceivedWith { Owner = Unsafe.AsPointer(ref this), Matcher = matcher };\n}\n");
        block.Append("public struct @SReceivedWith\n{\npublic void* Owner;\npublic @SMatcher Matcher;\n");
        block.Append("public int Matching(int line)\n{\nref @SReceived received = ref Unsafe.AsRef<@SReceived>(Owner);\nif (received.Log.Dropped(@HISTORY) > 0) Failure.Dropped(\"@S\"u8, received.Log.Dropped(@HISTORY), line);\nint matching = 0;\nfor (int i = 0; i < received.Log.Kept(@HISTORY); i++)\n{\nif (Matcher(in received[i])) matching++;\n}\nreturn matching;\n}\n");
        block.Append("public void Times(int count, [CallerLineNumber] int line = 0)\n{\nint matching = Matching(line);\nif (matching != count) Failure.CountMismatch(\"@S\"u8, \"exactly\"u8, count, matching, line);\n}\n");
        block.Append("public void Never([CallerLineNumber] int line = 0)\n{\nint matching = Matching(line);\nif (matching != 0) Failure.CountMismatch(\"@S\"u8, \"exactly\"u8, 0, matching, line);\n}\n");
        block.Append("public void AtLeast(int count, [CallerLineNumber] int line = 0)\n{\nint matching = Matching(line);\nif (matching < count) Failure.CountMismatch(\"@S\"u8, \"at least\"u8, count, matching, line);\n}\n}\n");
        Fill(ref block, slot, fields, returnType, history, rules);
        text.Append(block.AsString());
        block.Dispose();
        fields.Dispose();
        returnType.Dispose();
        return written;
    }

    public static bool WriteMethod(ref StringBuilder text, string slot, string methodName, MethodInfo method)
    {
        var signature = new StringBuilder(Builtin.ComptimeAllocator);
        var initializers = new StringBuilder(Builtin.ComptimeAllocator);
        var writeBack = new StringBuilder(Builtin.ComptimeAllocator);
        var returnType = new StringBuilder(Builtin.ComptimeAllocator);
        bool written = TypeNames.Write(ref returnType, method.ReturnType);
        bool first = true;
        foreach (var parameter in method.Parameters)
        {
            string name = Text.FromUtf8(parameter.Name).Value;
            if (!first) signature.Append(", ");
            first = false;
            if (parameter.Passing == Passing.Ref) signature.Append("ref ");
            else if (parameter.Passing == Passing.In) signature.Append("in ");
            else if (parameter.Passing == Passing.Out) signature.Append("out ");
            written = written && TypeNames.Write(ref signature, parameter.Type);
            signature.Append($" {name}");
            if (parameter.Passing != Passing.Out) initializers.Append($"{name} = {name}, ");
            if (parameter.Passing == Passing.Ref || parameter.Passing == Passing.Out) writeBack.Append($"{name} = subCall.{name};\n");
        }

        bool isVoid = method.ReturnType.Kind == TypeKind.Void;
        var block = new StringBuilder(Builtin.ComptimeAllocator);
        block.Append("public @R @METHOD(@SIGNATURE)\n{\nvar subCall = new @SCall { @INIT};\nReceived.@S.Record(in subCall);\n");
        block.Append(isVoid ? "" : "@R subResult = default;\n");
        block.Append("for (int subIndex = When.@S.Used - 1; subIndex >= 0; subIndex--)\n{\nref @SRule subRule = ref When.@S.Rules[subIndex];\nif (subRule.HasMatcher && !subRule.Matcher(in subCall)) continue;\n");
        if (isVoid)
        {
            block.Append("if (subRule.Kind == RuleKind.Handler) subRule.Handler(ref subCall);\n");
        }
        else
        {
            block.Append("if (subRule.Kind == RuleKind.Returns) subResult = subRule.Value;\n");
            block.Append("else if (subRule.Kind == RuleKind.Sequence && subRule.Values.Length > 0)\n{\nint at = subRule.Next < subRule.Values.Length ? subRule.Next : subRule.Values.Length - 1;\nsubResult = subRule.Values[at];\nif (subRule.Next < subRule.Values.Length) subRule.Next++;\n}\n");
            block.Append("else if (subRule.Kind == RuleKind.Handler) subResult = subRule.Handler(ref subCall);\n");
        }

        block.Append("break;\n}\n@WRITEBACK");
        block.Append(isVoid ? "}\n" : "return subResult;\n}\n");
        block.Replace("@SIGNATURE", signature.AsString());
        block.Replace("@INIT", initializers.AsString());
        block.Replace("@WRITEBACK", writeBack.AsString());
        block.Replace("@METHOD", methodName);
        block.Replace("@R", returnType.AsString());
        block.Replace("@S", slot);
        text.Append(block.AsString());
        block.Dispose();
        signature.Dispose();
        initializers.Dispose();
        writeBack.Dispose();
        returnType.Dispose();
        return written;
    }

    private static void Fill(ref StringBuilder block, string slot, StringBuilder fields, StringBuilder returnType, int history, int rules)
    {
        block.Replace("@FIELDS", fields.AsString());
        var number = new StringBuilder(Builtin.ComptimeAllocator);
        number.Append($"{rules}");
        block.Replace("@RULES", number.AsString());
        number.Clear();
        number.Append($"{history}");
        block.Replace("@HISTORY", number.AsString());
        number.Dispose();
        block.Replace("@R", returnType.AsString());
        block.Replace("@S", slot);
    }
}
