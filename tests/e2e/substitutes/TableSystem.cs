unsafe struct DeviceTable
{
    public delegate*<DeviceTable*, int, int> create;
    public delegate*<DeviceTable*, int, void> destroy;
    public delegate*<int> count;
    public delegate*<int, int*, int> fetch;
    public int version;
}

unsafe struct Allocator
{
    public const int Refused = -1;

    public int Make(DeviceTable* api, int size)
    {
        int id = api->create(api, size);
        if (id < 0) return Refused;
        api->destroy(api, id);
        return id;
    }

    public int Total(DeviceTable* api) => api->count();

    public int Info(DeviceTable* api, int id)
    {
        int info = 0;
        return api->fetch(id, &info) == 0 ? info : Refused;
    }
}

unsafe struct PlainTable
{
    public delegate*<PlainTable*, int, int> open;
    public delegate*<void*, void> close;
    public int version;
}

unsafe struct Session
{
    public int Run(PlainTable* api, void* context)
    {
        int handle = api->open(api, 3);
        api->close(context);
        return handle;
    }
}
