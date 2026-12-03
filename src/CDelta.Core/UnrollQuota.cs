namespace CDelta.Core;

internal sealed class UnrollQuota(long limit)
{
    private long _used;

    public bool Exceeded { get; private set; }

    public long Remaining => limit - _used;

    public void Use(long iterations) => _used += iterations;

    public void Exhaust() => Exceeded = true;
}
