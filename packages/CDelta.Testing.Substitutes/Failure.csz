using System.Diagnostics;
using Std;

namespace CDelta.Testing.Substitutes;

/// <summary>How a substitute reports a failed check or a misuse: a message on standard error, then a panic.</summary>
[StackTraceHidden]
public static class Failure
{
    /// <summary>Panics after a check wrote its message.</summary>
    public static void Raise() => throw Panic("substitute check failed"u8);

    /// <summary>Reports that <c>slot</c> received <c>received</c> calls where <c>wanted</c> <c>count</c> were expected.</summary>
    public static void CountMismatch(ReadOnlySpan<byte> slot, ReadOnlySpan<byte> wanted, int count, int received, int line)
    {
        Debug.Print($"{Text.FromUtf8(slot).Value}: expected {Text.FromUtf8(wanted).Value} {count} calls, received {received} (line {line})\n");
        Raise();
    }

    /// <summary>Reports that a check over the matching calls of <c>slot</c> cannot be answered because its history dropped calls.</summary>
    public static void Dropped(ReadOnlySpan<byte> slot, int dropped, int line)
    {
        Debug.Print($"{Text.FromUtf8(slot).Value}: {dropped} calls were dropped from the history (line {line})\n");
        Raise();
    }

    /// <summary>Reports that a slot has no room for another configuration.</summary>
    public static void RulesFull(ReadOnlySpan<byte> slot, int rules)
    {
        Debug.Print($"{Text.FromUtf8(slot).Value}: more than {rules} configurations\n");
        Raise();
    }

    /// <summary>Reports a call to a slot of a table substitute that was disposed or never initialized.</summary>
    public static void Released(ReadOnlySpan<byte> slot)
    {
        Debug.Print($"{Text.FromUtf8(slot).Value}: called on a substitute that is not initialized or was disposed\n");
        Raise();
    }

    /// <summary>Reports that every substitute of a table slot is live.</summary>
    public static void PoolFull(ReadOnlySpan<byte> slot, int capacity)
    {
        Debug.Print($"{Text.FromUtf8(slot).Value}: more than {capacity} live substitutes\n");
        Raise();
    }
}
