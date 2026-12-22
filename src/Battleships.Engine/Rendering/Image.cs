using Brutal.ImGuiApi;
using Brutal.ImGuiApi.Backends;
using Brutal.StbApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Battleships.Engine.Rendering;

/// <summary>A picture on the GPU for ImGui. Create it with <see cref="Renderer.LoadImage"/>, which also frees it.</summary>
public sealed class Image
{
    private readonly GraphicsDevice _graphics;
    private readonly VulkanBackend _ui;
    private readonly VkImage _image;
    private readonly VmaAllocation _memory;
    private readonly VkImageView _view;
    private readonly VkSampler _sampler;

    internal Image(GraphicsDevice graphics, VulkanBackend ui, VkCommandPool commandPool, string path)
    {
        (_graphics, _ui) = (graphics, ui);
        var device = graphics.Device;

        using var file = Stb.Load(path, 4);
        if (file.IsNull())
            throw new InvalidOperationException($"Cannot read the image {path}");
        (Width, Height) = (file.Width, file.Height);

        GraphicsDevice.Check(graphics.Allocator.CreateImage(
            new VkImageCreateInfo
            {
                ImageType = VkImageType._2D,
                Format = VkFormat.R8G8B8A8UNorm,
                Extent = new VkExtent3D { Width = Width, Height = Height, Depth = 1 },
                MipLevels = 1,
                ArrayLayers = 1,
                Samples = VkSampleCountFlags._1Bit,
                Usage = VkImageUsageFlags.SampledBit | VkImageUsageFlags.TransferDstBit,
            },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.Auto },
            out _image, out _memory, out _
        ));
        Upload(commandPool, file.AsSpan());

        _view = device.CreateImageView(
            new VkImageViewCreateInfo
            {
                Image = _image,
                ViewType = VkImageViewType._2D,
                Format = VkFormat.R8G8B8A8UNorm,
                SubresourceRange = Range,
            },
            null
        );
        _sampler = device.CreateSampler(
            new VkSamplerCreateInfo
            {
                MagFilter = VkFilter.Linear,
                MinFilter = VkFilter.Linear,
                AddressModeU = VkSamplerAddressMode.ClampToEdge,
                AddressModeV = VkSamplerAddressMode.ClampToEdge,
                AddressModeW = VkSamplerAddressMode.ClampToEdge,
            },
            null
        );
        Texture = ui.AddTexture(_sampler, _view, VkImageLayout.ShaderReadOnlyOptimal);
    }

    public int Width { get; }
    public int Height { get; }
    public ImTextureRef Texture { get; }

    private static VkImageSubresourceRange Range =>
        new() { AspectMask = VkImageAspectFlags.ColorBit, LevelCount = 1, LayerCount = 1 };

    internal void Dispose()
    {
        _ui.RemoveTexture(Texture);
        _graphics.Device.DestroySampler(_sampler, null);
        _graphics.Device.DestroyImageView(_view, null);
        _graphics.Allocator.DestroyImage(_image, _memory);
    }

    private void Upload(VkCommandPool commandPool, ReadOnlySpan<byte> pixels)
    {
        var device = _graphics.Device;
        var (buffer, memory) = _graphics.CreateBuffer(pixels, VkBufferUsageFlags.TransferSrcBit);
        var commands = device.AllocateCommandBuffer(
            new VkCommandBufferAllocateInfo { CommandPool = commandPool, Level = VkCommandBufferLevel.Primary }
        );

        commands.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);
        Transition(VkImageLayout.Undefined, VkImageLayout.TransferDstOptimal);
        commands.CopyBufferToImage(
            buffer,
            _image,
            VkImageLayout.TransferDstOptimal,
            [
                new VkBufferImageCopy
                {
                    ImageSubresource = new VkImageSubresourceLayers
                    {
                        AspectMask = VkImageAspectFlags.ColorBit,
                        LayerCount = 1,
                    },
                    ImageExtent = new VkExtent3D { Width = Width, Height = Height, Depth = 1 },
                },
            ]
        );
        Transition(VkImageLayout.TransferDstOptimal, VkImageLayout.ShaderReadOnlyOptimal);
        commands.End();

        _graphics.Queue.Submit([], [], [commands], [], VkFence.NullHandle);
        device.WaitIdle();
        device.FreeCommandBuffers(commandPool, [commands]);
        _graphics.Allocator.DestroyBuffer(buffer, memory);

        void Transition(VkImageLayout from, VkImageLayout to) =>
            commands.PipelineBarrier(
                VkPipelineStageFlags.AllCommandsBit,
                VkPipelineStageFlags.AllCommandsBit,
                VkDependencyFlags.None,
                [],
                [],
                [
                    new VkImageMemoryBarrier
                    {
                        SrcAccessMask = VkAccessFlags.MemoryWriteBit,
                        DstAccessMask = VkAccessFlags.MemoryReadBit | VkAccessFlags.MemoryWriteBit,
                        OldLayout = from,
                        NewLayout = to,
                        SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                        DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                        Image = _image,
                        SubresourceRange = Range,
                    },
                ]
            );
    }
}
