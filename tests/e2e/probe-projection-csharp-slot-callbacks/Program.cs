using System;
using Slots;

sealed class Doubler : TellerBase
{
    public override int Tell(TellerTellListen listen) => listen(20) * 2;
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

        return teller.Tell(value => value) == Success ? Success : 3;
    }
}
