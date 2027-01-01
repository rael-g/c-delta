using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.CSharp;

internal static class DotNetRefusals
{
    private const string ReasonText = "ann.text";
    private const string ReasonContext = "ann.context";
    private const string ReasonKept = "ann.kept";

    public static void Apply(ProjectionAnalysis analysis)
    {
        for (int i = 0; i < analysis.Functions.Count; i++)
        {
            FunctionShape shape = analysis.Functions[i];
            if (shape.IsProjected && !shape.Release && WritesText(shape))
            {
                shape.Refusal = ReasonText;
                analysis.Functions[i] = shape;
                analysis.Refusals.Add(new Refusal(shape.Key, ReasonText));
            }
            else if (shape.IsProjected && !shape.Release && !Bounded(analysis, shape))
            {
                shape.Refusal = ReasonKept;
                analysis.Functions[i] = shape;
                analysis.Refusals.Add(new Refusal(shape.Key, ReasonKept));
            }
            else if (shape.IsProjected && !shape.Release && !HeldCallbacks.CanFree(analysis, shape))
            {
                shape.Refusal = ReasonContext;
                analysis.Functions[i] = shape;
                analysis.Refusals.Add(new Refusal(shape.Key, ReasonContext));
            }
        }

        foreach (StructMethods set in analysis.StructMethods)
        {
            _ = Remove(analysis, set.Key, set.Methods, false);
        }

        foreach (TableShape table in analysis.Tables)
        {
            table.Refused.AddRange(Remove(analysis, table.Key, table.Slots, true));
        }

        foreach (TableShape table in analysis.ContextTables)
        {
            table.Refused.AddRange(Remove(analysis, table.Key, table.Slots, false));
        }

        analysis.LeaveCallbackSlotsUnanswered(DotNetEmitter.CanPassBackCallback);
        analysis.Refusals.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
    }

    private static bool Bounded(ProjectionAnalysis analysis, FunctionShape shape) =>
        shape.Params.Where(item => item.Lent).All(item =>
            item.Role == ParamRole.Sequence && item.Written < 0 && item.LentUntil >= 0
            && analysis.Module.Types[shape.Params[item.Count].Type.Index].Kind != TypeKind.Ptr
            && shape.Params[item.LentUntil] is { Role: ParamRole.Callback, Scope: CallbackScope.Once });

    private static bool WritesText(FunctionShape shape) => shape.Params.Exists(item => item.Role == ParamRole.TextInOut || item.Role == ParamRole.TextArray && !item.ConstPointee);

    private static bool HoldsCallback(FunctionShape shape) => HeldCallbacks.Of(shape).Any();

    private static List<Refusal> Remove(ProjectionAnalysis analysis, string owner, List<SlotShape> slots, bool callerKeeps)
    {
        bool Holds(FunctionShape shape) => HoldsCallback(shape) && !(callerKeeps && HeldCallbacks.OnSlot(shape));

        var removed = new List<Refusal>();
        var taking = new List<Refusal>();
        foreach (SlotShape slot in slots.Where(slot => WritesText(slot.Shape) || Holds(slot.Shape)).ToList())
        {
            slots.Remove(slot);
            var refusal = new Refusal(owner + "." + slot.Field, WritesText(slot.Shape) ? ReasonText : ReasonContext);
            removed.Add(refusal);
            if (!slot.LeftNull)
            {
                taking.Add(refusal);
            }
        }

        analysis.Refusals.AddRange(removed);
        return taking;
    }
}
