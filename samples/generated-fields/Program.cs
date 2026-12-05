using Std;

[AttributeUsage(AttributeTargets.Struct)]
class FromInputAttribute : Attribute
{
}

[FromInput]
partial struct Settings
{
}

static class Program
{
    static int Main()
    {
        var settings = new Settings { Width = 3, Height = 4, Depth = 5 };
        return settings.Width + settings.Height + settings.Depth - Settings.FieldCount - 9;
    }
}
