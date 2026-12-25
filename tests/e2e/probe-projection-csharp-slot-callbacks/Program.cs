using System;
using Slots;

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

        return teller.Tell(value => value) == Success ? Success : 3;
    }
}
