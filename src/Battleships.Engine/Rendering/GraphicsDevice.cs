using Battleships.Engine.Platform;
using Brutal.GlfwApi;
using Brutal.Strings;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Battleships.Engine.Rendering;

/// <summary>The Vulkan objects that live as long as the window: instance, surface, device, queue and memory.</summary>
internal sealed class GraphicsDevice : IDisposable
{
    private readonly Instance _instance;

    public unsafe GraphicsDevice(GameWindow window)
    {
        var instanceExtensions = new HashSet<string>();
        VulkanHelpers.AddPlatformRequiredExtensions(instanceExtensions);
        var required = Glfw.GetRequiredInstanceExtensions(out var requiredCount);
        for (var i = 0; i < requiredCount; i++)
            instanceExtensions.Add(Utf8.GetString(required[i]));

        // Only the usual loader knows this extension. The macOS download has MoltenVK alone, without a loader.
        var flags = VulkanHelpers.GetPlatformRequiredInstanceCreateFlags();
        if (!IsSupported(VK.KHR_PORTABILITY_ENUMERATION_EXTENSION_NAME))
        {
            instanceExtensions.Remove(VK.KHR_PORTABILITY_ENUMERATION_EXTENSION_NAME);
            flags &= ~VkInstanceCreateFlags.EnumeratePortabilityBitKHR;
        }

        _instance = Vulkan.CreateInstance(
            new Instance.CreateInfo
            {
                AppInfo = new VkApplicationInfo { ApiVersion = (int)VulkanHelpers.Api.VERSION_1_3 },
                Flags = flags,
                EnabledExtensions = instanceExtensions,
                EnabledLayers = [],
            }
        );

        if (Glfw.CreateWindowSurface(_instance.VkHandle, window.Handle, out var surface) != (int)VkResult.Success)
            throw new InvalidOperationException("Failed to create a Vulkan surface for the window");
        Surface = new VkSurfaceKHR((nint)surface);

        (PhysicalDevice, var queueFamily) = FindDevice();
        QueueFamily = queueFamily;

        var deviceExtensions = new HashSet<string>();
        VulkanHelpers.AddSwapchainExtensions(deviceExtensions);
        VulkanHelpers.AddMandatoryIfSupportedDeviceExtensions(deviceExtensions, PhysicalDevice);

        var priority = 1f;
        Device = PhysicalDevice.CreateDevice(
            new DeviceEx.CreateInfo
            {
                Extensions = deviceExtensions,
                QueueCreateInfos =
                [
                    new VkDeviceQueueCreateInfo
                    {
                        QueueFamilyIndex = queueFamily,
                        QueueCount = 1,
                        QueuePriorities = &priority,
                    },
                ],
            }
        );
        Queue = Device.GetQueue(queueFamily, 0);
        Allocator = Device.CreateVmaAllocator(
            new VmaAllocatorCreateInfo
            {
                Instance = _instance,
                PhysicalDevice = PhysicalDevice,
                Device = Device,
                VulkanApiVersion = (uint)VulkanHelpers.Api.VERSION_1_3,
            }
        );
    }

    public VkSurfaceKHR Surface { get; }
    public PhysicalDevice PhysicalDevice { get; }
    public DeviceEx Device { get; }
    public Queue Queue { get; }
    public int QueueFamily { get; }
    public VmaAllocator Allocator { get; }

    /// <summary>A buffer the CPU can write, filled with the data.</summary>
    public unsafe (VkBuffer Buffer, VmaAllocation Memory) CreateBuffer<T>(
        ReadOnlySpan<T> data, VkBufferUsageFlags usage
    )
        where T : unmanaged
    {
        var size = Brutal.ByteSize.Of(data);
        Check(Allocator.CreateBuffer(
            new VkBufferCreateInfo { Size = size, Usage = usage },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessSequentialWriteBit | VmaAllocationCreateFlags.MappedBit,
            },
            out var buffer, out var memory, out var info
        ));
        data.CopyTo(new Span<T>((void*)info.PMappedData, data.Length));
        Allocator.FlushAllocation(memory, Brutal.ByteSize.Zero, size);
        return (buffer, memory);
    }

    public static void Check(VkResult result)
    {
        if (result < 0)
            throw new VkResultError(result, $"Vulkan call failed: {result}");
    }

    public void Dispose()
    {
        Device.DestroyVmaAllocator(Allocator);
        Device.Dispose();
        _instance.DestroySurfaceKHR(Surface, null);
        _instance.Dispose();
    }

    private static unsafe bool IsSupported(string instanceExtension)
    {
        var extensions = new VkExtensionProperties[Vulkan.EnumerateInstanceExtensionProperties_Count([])];
        Vulkan.EnumerateInstanceExtensionProperties_Write([], extensions);
        foreach (var extension in extensions)
            if (Utf8.GetString(extension.ExtensionName) == instanceExtension)
                return true;

        return false;
    }

    private (PhysicalDevice, int) FindDevice()
    {
        // Prefer a discrete GPU when there is a choice.
        foreach (var device in _instance.PhysicalDevices.OrderByDescending(d =>
                     d.GetProperties().DeviceType == VkPhysicalDeviceType.DiscreteGpu))
        {
            var families = new VkQueueFamilyProperties[device.GetQueueFamilyProperties_Count()];
            device.GetQueueFamilyProperties_Write(families);
            for (var i = 0; i < families.Length; i++)
                if ((families[i].QueueFlags & VkQueueFlags.GraphicsBit) != 0 && device.GetSurfaceSupportKHR(i, Surface))
                    return (device, i);
        }

        throw new InvalidOperationException("No graphics card can draw to the window with Vulkan");
    }
}
