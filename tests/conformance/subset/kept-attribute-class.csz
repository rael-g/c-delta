[AttributeUsage(AttributeTargets.Struct)]
class TagAttribute : Attribute
{
    public TagAttribute(int value)
    {
    }
}

[Tag(3)]
struct Tagged
{
    public int X;
}

static class Program
{
    static int Main() => new Tagged().X;
}
