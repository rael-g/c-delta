using Vulkan;

[Import("vulkan/vulkan_core.h", Only = ["vkEnumerateInstanceExtensionProperties", "vkEnumerateInstanceVersion", "vkCreateInstance", "vkDestroyInstance", "vkEnumeratePhysicalDevices", "VkQueueFlagBits", "VkResult"], Project = "Vulkan")]
public static unsafe partial class Raw { }

static class Program
{
    static int Main()
    {
        QueueFlagBits queues = QueueFlagBits.GraphicsBit | QueueFlagBits.ComputeBit;
        uint version = 0;
        ResultCode result = Api.EnumerateInstanceVersion(out version);
        return result == ResultCode.Success && queues != QueueFlagBits.TransferBit ? (int)version : 1;
    }
}
