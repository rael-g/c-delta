file struct Reading
{
    public int Shown;
    int _kept;
    internal int _shared;

    public Reading(int shown, int kept)
    {
        Shown = shown;
        _kept = kept;
        _shared = shown + kept;
    }

    public int Kept() => _kept;
}

static class Program
{
    static int Main()
    {
        var reading = new Reading(3, 4);
        if (reading.Shown != 3 || reading.Kept() != 4) return 1;
        return reading._shared == 7 ? 0 : 2;
    }
}
