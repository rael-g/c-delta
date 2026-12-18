interface IDevice
{
    int CreateBuffer(int size);
    void DestroyBuffer(int id);
    bool Query(int id, out int info);
    int Draw(int id);
    int Draw(int id, int count);
}

struct Renderer<TDevice> where TDevice : IDevice
{
    public const int RefusedSize = -1;
    public const int LargestBuffer = 64;

    public int Upload(ref TDevice device, int size)
    {
        if (size > LargestBuffer) return RefusedSize;
        int id = device.CreateBuffer(size);
        device.DestroyBuffer(id);
        return id;
    }

    public int Describe(ref TDevice device, int id)
    {
        if (!device.Query(id, out int info)) return RefusedSize;
        return info;
    }
}
