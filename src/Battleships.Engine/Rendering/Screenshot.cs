using Brutal;
using Brutal.Numerics;
using Brutal.StbApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;
using System.Runtime.InteropServices;

namespace Battleships.Engine.Rendering;

/// <summary>Copies a finished window image to memory the CPU can read.</summary>
internal sealed class Screenshot
{
    private readonly GraphicsDevice _graphics;
    private readonly VkExtent2D _extent;
    private readonly VkBuffer _buffer;
    private readonly VmaAllocation _memory;
    private readonly nint _pixels;

    /// <summary>Records the copy. Call it after the render pass, before the commands end.</summary>
    public unsafe Screenshot(GraphicsDevice graphics, CommandBuffer commands, Swapchain swapchain, int image)
    {
        _graphics = graphics;
        _extent = swapchain.Extent;
        GraphicsDevice.Check(graphics.Allocator.CreateBuffer(
            new VkBufferCreateInfo
            {
                Size = ByteSize.Of<byte4>(_extent.Width * _extent.Height),
                Usage = VkBufferUsageFlags.TransferDstBit,
            },
            new VmaAllocationCreateInfo
            {
                Usage = VmaMemoryUsage.Auto,
                Flags = VmaAllocationCreateFlags.HostAccessRandomBit | VmaAllocationCreateFlags.MappedBit,
                RequiredFlags = VkMemoryPropertyFlags.HostCoherentBit,
            },
            out _buffer, out _memory, out var info
        ));
        _pixels = (nint)info.PMappedData;

        Transition(VkImageLayout.PresentSrcKHR, VkImageLayout.TransferSrcOptimal);
        commands.CopyImageToBuffer(
            swapchain.Images[image],
            VkImageLayout.TransferSrcOptimal,
            _buffer,
            [
                new VkBufferImageCopy
                {
                    ImageSubresource = new VkImageSubresourceLayers
                    {
                        AspectMask = VkImageAspectFlags.ColorBit,
                        LayerCount = 1,
                    },
                    ImageExtent = new VkExtent3D { Width = _extent.Width, Height = _extent.Height, Depth = 1 },
                },
            ]
        );
        Transition(VkImageLayout.TransferSrcOptimal, VkImageLayout.PresentSrcKHR);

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
                        DstAccessMask = VkAccessFlags.MemoryReadBit,
                        OldLayout = from,
                        NewLayout = to,
                        SrcQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                        DstQueueFamilyIndex = VK.QUEUE_FAMILY_IGNORED,
                        Image = swapchain.Images[image],
                        SubresourceRange = new VkImageSubresourceRange
                        {
                            AspectMask = VkImageAspectFlags.ColorBit,
                            LevelCount = 1,
                            LayerCount = 1,
                        },
                    },
                ]
            );
    }

    /// <summary>Writes the PNG once the GPU has finished, and frees the memory.</summary>
    public unsafe void Save(string path, VkFormat format)
    {
        var source = new ReadOnlySpan<byte4>((void*)_pixels, _extent.Width * _extent.Height);
        var pixels = new byte3[source.Length];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = format == VkFormat.B8G8R8A8UNorm
                ? new byte3(source[i].Z, source[i].Y, source[i].X)
                : new byte3(source[i].X, source[i].Y, source[i].Z);
        _graphics.Allocator.DestroyBuffer(_buffer, _memory);
        Stb.WritePng(path, _extent.Width, _extent.Height, 3, MemoryMarshal.AsBytes(pixels.AsSpan()));
    }
}
