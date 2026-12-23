using Vulkan;

static class Program
{
    private const int Success = 42;
    private const uint FirstVersion = 1u << 22;

    static int Main()
    {
        ResultCode result = Api.EnumerateInstanceVersion(out uint version);
        if (result != ResultCode.Success || version < FirstVersion)
        {
            return 1;
        }

        uint count = Api.EnumerateInstanceExtensionPropertiesCount(null);
        ExtensionProperties[] room = new ExtensionProperties[count];
        var filled = Api.EnumerateInstanceExtensionProperties(null, room);
        foreach (ref readonly ExtensionProperties extension in filled)
        {
            if (extension.ExtensionName[0] == 0 || extension.SpecVersion == 0)
            {
                return 2;
            }
        }

        QueueFlagBits queues = QueueFlagBits.GraphicsBit | QueueFlagBits.ComputeBit;
        return filled.Length == count && count > 0 && queues != QueueFlagBits.TransferBit ? Success : 3;
    }
}
