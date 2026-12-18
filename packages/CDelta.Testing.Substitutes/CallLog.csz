using System.Diagnostics;
using System.Runtime.CompilerServices;
using Std;

namespace CDelta.Testing.Substitutes;

/// <summary>The counters of one slot: how many calls it received and the numbers of its first and latest, over a ring of recorded calls the caller owns.</summary>
public struct CallLog
{
    /// <summary>How many calls were received, including those dropped from the ring.</summary>
    public int Total;

    /// <summary>The number of the first call.</summary>
    public long First;

    /// <summary>The number of the latest call.</summary>
    public long Last;

    /// <summary>Records a call, taking a number from the shared counter, and gives the position of the ring of <c>capacity</c> entries that the call is written to.</summary>
    public int Record(int capacity)
    {
        long number = Substitutes.NextNumber();
        if (Total == 0) First = number;
        Last = number;
        int position = Total % capacity;
        Total++;
        return position;
    }

    /// <summary>How many calls the ring of <c>capacity</c> entries still holds.</summary>
    public readonly int Kept(int capacity) => Total < capacity ? Total : capacity;

    /// <summary>How many calls were dropped from the ring of <c>capacity</c> entries.</summary>
    public readonly int Dropped(int capacity) => Total - Kept(capacity);

    /// <summary>Gives the position in the ring of <c>capacity</c> entries of the kept call <c>index</c>, the oldest kept at <c>0</c>, and panics when there is none.</summary>
    [StackTraceHidden]
    public readonly int PositionOf(ReadOnlySpan<byte> slot, int index, int capacity, [CallerLineNumber] int line = 0)
    {
        if (index < 0 || index >= Kept(capacity))
        {
            Debug.Print($"{Text.FromUtf8(slot).Value}: expected a kept call at index {index}, {Kept(capacity)} kept (line {line})\n");
            Failure.Raise();
        }

        return (Dropped(capacity) + index) % capacity;
    }

    /// <summary>Gives the position in the ring of <c>capacity</c> entries of the latest call, and panics when there is none.</summary>
    [StackTraceHidden]
    public readonly int LastPosition(ReadOnlySpan<byte> slot, int capacity, [CallerLineNumber] int line = 0)
    {
        if (Total == 0)
        {
            Debug.Print($"{Text.FromUtf8(slot).Value}: expected a last call, received 0 calls (line {line})\n");
            Failure.Raise();
        }

        return (Total - 1) % capacity;
    }

    /// <summary>Describes the calls for <c>InOrder</c>.</summary>
    public readonly CallOrder Order(ReadOnlySpan<byte> slot) => new(slot, Total, First, Last);

    /// <summary>Panics unless exactly <c>count</c> calls were received.</summary>
    [StackTraceHidden]
    public readonly void Times(ReadOnlySpan<byte> slot, int count, [CallerLineNumber] int line = 0)
    {
        if (Total != count)
        {
            Debug.Print($"{Text.FromUtf8(slot).Value}: expected {count} calls, received {Total} (line {line})\n");
            Failure.Raise();
        }
    }

    /// <summary>Panics when any call was received.</summary>
    [StackTraceHidden]
    public readonly void Never(ReadOnlySpan<byte> slot, [CallerLineNumber] int line = 0)
    {
        if (Total != 0)
        {
            Debug.Print($"{Text.FromUtf8(slot).Value}: expected no calls, received {Total} (line {line})\n");
            Failure.Raise();
        }
    }

    /// <summary>Panics unless at least <c>count</c> calls were received.</summary>
    [StackTraceHidden]
    public readonly void AtLeast(ReadOnlySpan<byte> slot, int count, [CallerLineNumber] int line = 0)
    {
        if (Total < count)
        {
            Debug.Print($"{Text.FromUtf8(slot).Value}: expected at least {count} calls, received {Total} (line {line})\n");
            Failure.Raise();
        }
    }

    /// <summary>Panics unless this slot received as many calls as <c>other</c>.</summary>
    [StackTraceHidden]
    public readonly void SameAs(ReadOnlySpan<byte> slot, ReadOnlySpan<byte> otherSlot, in CallLog other, [CallerLineNumber] int line = 0)
    {
        if (Total != other.Total)
        {
            Debug.Print($"{Text.FromUtf8(slot).Value}: expected as many calls as {Text.FromUtf8(otherSlot).Value} ({other.Total}), received {Total} (line {line})\n");
            Failure.Raise();
        }
    }
}
