using System.Diagnostics;
using System.Runtime.CompilerServices;
using Std;

namespace CDelta.Testing.Substitutes;

/// <summary>Checks that span several substitutes.</summary>
public static class Substitutes
{
    /// <summary>How many call numbers were given.</summary>
    public static long Issued;

    /// <summary>Gives the next call number, one counter for every substitute.</summary>
    public static long NextNumber() => ++Issued;

    /// <summary>Panics unless every slot was called and all calls of each came before the first call of the next.</summary>
    public static void InOrder(ReadOnlySpan<CallOrder> slots, [CallerLineNumber] int line = 0)
    {
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Count == 0)
            {
                Debug.Print($"InOrder: {Text.FromUtf8(slots[i].Name).Value} expected at least 1 call, received 0 (line {line})\n");
                Failure.Raise();
            }

            if (i > 0 && slots[i - 1].Last > slots[i].First)
            {
                Debug.Print($"InOrder: {Text.FromUtf8(slots[i - 1].Name).Value} was called after {Text.FromUtf8(slots[i].Name).Value} started (line {line})\n");
                Failure.Raise();
            }
        }
    }
}
