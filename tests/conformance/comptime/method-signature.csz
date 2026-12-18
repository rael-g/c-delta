using System;
using CDelta;

delegate void Plain(int value);

struct Enemy
{
    public static int Twice(int value) => value * 2;
}

static class Program
{
    static Plain Bind() => TypeInfo.Of<Enemy>().Methods[0].As<Plain>();

    public static readonly Plain Wrong = Bind();

    static int Main()
    {
        Wrong(1);
        return 0;
    }
}
