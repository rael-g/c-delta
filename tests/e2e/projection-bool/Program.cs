using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Flags;

unsafe
{
    Check(1, Api.IsEven(4) && !Api.IsEven(3));
    Check(2, Api.Not(false) && !Api.Not(true));
    Check(3, Api.Both(true, true) && !Api.Both(true, false) && !Api.Both(false, true));
    for (int bits = 0; bits < 256; bits++)
    {
        bool On(int bit) => (bits >> bit & 1) != 0;
        Check(4, Api.Mask(On(0), On(1), On(2), On(3), On(4), On(5), On(6), On(7)) == bits);
    }

    Item flipped = Api.Flip(new Item { On = true, Tag = 9, Off = false });
    Check(5, !flipped.On && flipped.Tag == 9 && flipped.Off);
    Check(6, sizeof(Item) == 3 && sizeof(Raw.fl_item) == 3);
    Api.Read(5, out bool set);
    Api.Read(0, out bool clear);
    Check(7, set && !clear);
    Check(8, Api.Apply(value => !value, false) && !Api.Apply(value => !value, true));
    Check(9, Raw.fl_call(&Negate, false) && !Raw.fl_call(&Negate, true));
    var negator = Raw.fl_negator();
    Check(10, negator(false) && !negator(true));
}

return 42;

static void Check(int code, bool passed)
{
    if (!passed)
    {
        System.Environment.Exit(code);
    }
}

[UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
static bool Negate(bool value) => !value;
