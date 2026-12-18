using CDelta;

delegate int Plain(int value);

struct Store
{
    public int Pick<T>(int value) => value;
}

static class Program
{
    static Plain Bind() => TypeInfo.Of<Store>().GenericMethods[0].As<Plain>();

    public static readonly Plain Bound = Bind();

    static int Main() => Bound(1);
}
