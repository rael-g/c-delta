using CDelta.Ir;
using CDelta.Projection;

namespace CDelta.Projection.CSharp;

internal static class DotNetRefusals
{
    private const string ReasonText = "ann.text";
    private const string ReasonContext = "ann.context";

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
            else if (shape.IsProjected && !shape.Release && !HeldCallbacks.CanFree(analysis, shape))
            {
                shape.Refusal = ReasonContext;
                analysis.Functions[i] = shape;
                analysis.Refusals.Add(new Refusal(shape.Key, ReasonContext));
            }
        }

        foreach (StructMethods set in analysis.StructMethods)
        {
            _ = Remove(analysis, set.Key, set.Methods);
        }

        foreach (TableShape table in analysis.Tables.Concat(analysis.ContextTables))
        {
            table.Refused.AddRange(Remove(analysis, table.Key, table.Slots));
        }

        analysis.Refusals.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
    }

    private static bool WritesText(FunctionShape shape) => shape.Params.Exists(item => item.Role == ParamRole.TextInOut || item.Role == ParamRole.TextArray && !item.ConstPointee);

    private static bool HoldsCallback(FunctionShape shape) => HeldCallbacks.Of(shape).Any();

    private static List<Refusal> Remove(ProjectionAnalysis analysis, string owner, List<SlotShape> slots)
    {
        var removed = new List<Refusal>();
        foreach (SlotShape slot in slots.Where(slot => WritesText(slot.Shape) || HoldsCallback(slot.Shape)).ToList())
        {
            slots.Remove(slot);
            removed.Add(new Refusal(owner + "." + slot.Field, WritesText(slot.Shape) ? ReasonText : ReasonContext));
        }

        analysis.Refusals.AddRange(removed);
        return removed;
    }
}
