using System;
using Slots;

sealed class Doubler : TellerBase
{
    private TellerHoldListen? _held;

    public override int Tell(TellerTellListen listen) => listen(20) * 2;

    public override void Hold(TellerHoldListen listen) => _held = listen;

    public override int Fire(int value) => _held!(value);
}

static class Program
{
    private const int Success = 42;

    static int Main()
    {
        ITeller teller = Api.TellerNative();
        if (teller.Tell(value => value) != Success)
        {
            return 1;
        }

        try
        {
            teller.Tell(_ => throw new InvalidOperationException("listen"));
            return 2;
        }
        catch (InvalidOperationException exception) when (exception.Message == "listen")
        {
        }

        using var doubler = new Doubler();
        if (Api.TellerDrive(doubler) != Success)
        {
            return 4;
        }

        if (Api.TellerKeepDrive(doubler) != Success)
        {
            return 5;
        }

        int extra = 1;
        teller.Hold(value => value + extra);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        if (teller.Fire(41) != Success)
        {
            return 6;
        }

        ((IDisposable)teller).Dispose();
        return teller.Tell(value => value) == Success ? Success : 3;
    }
}
