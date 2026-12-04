[Import("shapes.h")]
static unsafe partial class Shapes { }

static class Program
{
    static int Main() => Shapes.shapes_value();
}
