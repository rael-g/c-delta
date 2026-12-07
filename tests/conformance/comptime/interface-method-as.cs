using CDelta;

delegate int Plain(int value);

interface IWorker
{
    int Twice(int value) => value * 2;
}

static class Program
{
    static Plain Bind() => TypeInfo.Of<IWorker>().Methods[0].As<Plain>();

    public static readonly Plain Bound = Bind();

    static int Main() => Bound(1);
}
