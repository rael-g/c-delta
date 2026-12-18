using Std;

namespace CDelta.Testing.Substitutes;

static class CallLogTests
{
    private const int Capacity = 3;

    [Test]
    static Result RingKeepsTheLatestCalls()
    {
        var log = new CallLog();
        for (int i = 0; i < 5; i++) log.Record(Capacity);
        Assert.Equal(5, log.Total).Try();
        Assert.Equal(Capacity, log.Kept(Capacity)).Try();
        Assert.Equal(2, log.Dropped(Capacity)).Try();
        Assert.Equal(2, log.PositionOf("slot"u8, 0, Capacity)).Try();
        Assert.Equal(1, log.LastPosition("slot"u8, Capacity)).Try();
        return default;
    }

    [Test]
    static Result ChecksCountCalls()
    {
        var log = new CallLog();
        log.Never("slot"u8);
        log.Record(Capacity);
        log.Record(Capacity);
        log.Times("slot"u8, 2);
        log.AtLeast("slot"u8, 1);
        var other = new CallLog();
        other.Record(Capacity);
        other.Record(Capacity);
        log.SameAs("slot"u8, "other"u8, other);
        return default;
    }
}
