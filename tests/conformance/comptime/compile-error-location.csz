static class Program
{
    public struct Scene
    {
        public float Depth;
        public bool Visible;
    }

    static int Floats(TypeInfo type)
    {
        int count = 0;
        foreach (var field in type.Fields)
        {
            if (field.Type != TypeInfo.Of<float>())
                CompileError("a scene cannot write a field of this type", field.Location);
            count++;
        }

        return count;
    }

    static int Main() => Comptime(() => Floats(TypeInfo.Of<Scene>()));
}
