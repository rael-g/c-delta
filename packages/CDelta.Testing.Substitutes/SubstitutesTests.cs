using Std;

namespace CDelta.Testing.Substitutes;

static class SubstitutesTests
{
    private const int Capacity = 4;

    [Test]
    static void InOrderAcceptsSeparateRuns()
    {
        var first = new CallLog();
        var second = new CallLog();
        first.Record(Capacity);
        first.Record(Capacity);
        second.Record(Capacity);
        Substitutes.InOrder([first.Order("first"u8), second.Order("second"u8)]);
    }
}
