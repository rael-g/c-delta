using CDelta;
using System;

interface IShape
{
    int Sides();
}

struct Plain
{
}

static class P
{
    public static int Main() => Comptime(() => TypeInfo.Of<Plain>().Implementation(typeof(IShape)).Length);
}
