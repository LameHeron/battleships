using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Battleships.Engine.Rendering;

/// <summary>The images shown in the window, with the smoothed color and depth targets drawn before them.</summary>
internal sealed class Swapchain : IDisposable
{
    public const VkSampleCountFlags Samples = VkSampleCountFlags._4Bit;
    private const VkFormat DepthFormat = VkFormat.D32SFloat;

    private readonly GraphicsDevice _graphics;
    private readonly List<(VkImage Image, VmaAllocation Memory, VkImageView View)> _targets = [];
    private readonly VkImageView[] _views;

    public unsafe Swapchain(GraphicsDevice graphics, VkSurfaceFormatKHR format, VkRenderPass renderPass, int2 size)
    {
        _graphics = graphics;
        var device = graphics.Device;
        var capabilities = graphics.PhysicalDevice.GetSurfaceCapabilitiesKHR(graphics.Surface);

        // The surface reports -1 when it lets the swapchain choose.
        var extent = capabilities.CurrentExtent;
        if (extent.Width == -1)
            extent = new VkExtent2D(
                Math.Clamp(size.X, capabilities.MinImageExtent.Width, capabilities.MaxImageExtent.Width),
                Math.Clamp(size.Y, capabilities.MinImageExtent.Height, capabilities.MaxImageExtent.Height)
            );
        Extent = extent;

        var count = Math.Max(capabilities.MinImageCount, 2);
        if (capabilities.MaxImageCount > 0)
            count = Math.Min(count, capabilities.MaxImageCount);

        VkCompositeAlphaFlagsKHR[] alphaModes =
        [
            VkCompositeAlphaFlagsKHR.OpaqueBitKHR,
            VkCompositeAlphaFlagsKHR.PreMultipliedBitKHR,
            VkCompositeAlphaFlagsKHR.PostMultipliedBitKHR,
            VkCompositeAlphaFlagsKHR.InheritBitKHR,
        ];

        Handle = device.CreateSwapchainKHR(
            new VkSwapchainCreateInfoKHR
            {
                Surface = graphics.Surface,
                MinImageCount = count,
                ImageFormat = format.Format,
                ImageColorSpace = format.ColorSpace,
                ImageExtent = extent,
                ImageArrayLayers = 1,
                ImageUsage = VkImageUsageFlags.ColorAttachmentBit | VkImageUsageFlags.TransferSrcBit,
                ImageSharingMode = VkSharingMode.Exclusive,
                PreTransform = capabilities.CurrentTransform,
                CompositeAlpha = alphaModes.First(mode => (capabilities.SupportedCompositeAlpha & mode) != 0),
                PresentMode = VkPresentModeKHR.FifoKHR,
                Clipped = true,
            },
            null
        );

        Images = new VkImage[device.GetSwapchainImagesKHR_Count(Handle)];
        device.GetSwapchainImagesKHR_Write(Handle, Images);

        var color = CreateTarget(format.Format, VkImageUsageFlags.ColorAttachmentBit, VkImageAspectFlags.ColorBit);
        var depth = CreateTarget(DepthFormat, VkImageUsageFlags.DepthStencilAttachmentBit, VkImageAspectFlags.DepthBit);

        _views = new VkImageView[Images.Length];
        Framebuffers = new VkFramebuffer[Images.Length];
        RenderFinished = new VkSemaphore[Images.Length];
        var attachments = stackalloc VkImageView[3];
        for (var i = 0; i < Images.Length; i++)
        {
            _views[i] = CreateView(Images[i], format.Format, VkImageAspectFlags.ColorBit);
            (attachments[0], attachments[1], attachments[2]) = (color, depth, _views[i]);
            Framebuffers[i] = device.CreateFramebuffer(
                new VkFramebufferCreateInfo
                {
                    RenderPass = renderPass,
                    AttachmentCount = 3,
                    Attachments = attachments,
                    Width = extent.Width,
                    Height = extent.Height,
                    Layers = 1,
                },
                null
            );
            RenderFinished[i] = device.CreateSemaphore(new VkSemaphoreCreateInfo(), null);
        }
    }

    public VkSwapchainKHR Handle { get; }
    public VkExtent2D Extent { get; }
    public VkImage[] Images { get; }
    public VkFramebuffer[] Framebuffers { get; }
    public VkSemaphore[] RenderFinished { get; }

    /// <summary>8-bit color without automatic gamma: the shaders and ImGui both write display-ready values.</summary>
    public static VkSurfaceFormatKHR ChooseFormat(GraphicsDevice graphics)
    {
        var formats = new VkSurfaceFormatKHR[graphics.PhysicalDevice.GetSurfaceFormatsKHR_Count(graphics.Surface)];
        graphics.PhysicalDevice.GetSurfaceFormatsKHR_Write(graphics.Surface, formats);
        foreach (var format in formats)
            if (format.Format is VkFormat.B8G8R8A8UNorm or VkFormat.R8G8B8A8UNorm)
                return format;
        throw new NotSupportedException("The window has no 8-bit color format");
    }

    /// <summary>Draws into a multisampled image, then resolves it into the window's image.</summary>
    public static unsafe VkRenderPass CreateRenderPass(GraphicsDevice graphics, VkFormat colorFormat)
    {
        var attachments = stackalloc VkAttachmentDescription[3];
        attachments[0] = new VkAttachmentDescription
        {
            Format = colorFormat,
            Samples = Samples,
            LoadOp = VkAttachmentLoadOp.Clear,
            StoreOp = VkAttachmentStoreOp.DontCare,
            StencilLoadOp = VkAttachmentLoadOp.DontCare,
            StencilStoreOp = VkAttachmentStoreOp.DontCare,
            FinalLayout = VkImageLayout.ColorAttachmentOptimal,
        };
        attachments[1] = attachments[0] with
        {
            Format = DepthFormat,
            FinalLayout = VkImageLayout.DepthStencilAttachmentOptimal,
        };
        attachments[2] = attachments[0] with
        {
            Samples = VkSampleCountFlags._1Bit,
            LoadOp = VkAttachmentLoadOp.DontCare,
            StoreOp = VkAttachmentStoreOp.Store,
            FinalLayout = VkImageLayout.PresentSrcKHR,
        };

        var color = new VkAttachmentReference { Attachment = 0, Layout = VkImageLayout.ColorAttachmentOptimal };
        var depth = new VkAttachmentReference { Attachment = 1, Layout = VkImageLayout.DepthStencilAttachmentOptimal };
        var resolve = new VkAttachmentReference { Attachment = 2, Layout = VkImageLayout.ColorAttachmentOptimal };
        var subpass = new VkSubpassDescription
        {
            PipelineBindPoint = VkPipelineBindPoint.Graphics,
            ColorAttachmentCount = 1,
            ColorAttachments = &color,
            ResolveAttachments = &resolve,
            DepthStencilAttachment = &depth,
        };

        const VkPipelineStageFlags stages =
            VkPipelineStageFlags.ColorAttachmentOutputBit
            | VkPipelineStageFlags.EarlyFragmentTestsBit
            | VkPipelineStageFlags.LateFragmentTestsBit;
        var dependency = new VkSubpassDependency
        {
            SrcSubpass = VK.SUBPASS_EXTERNAL,
            DstSubpass = 0,
            SrcStageMask = stages,
            DstStageMask = stages,
            SrcAccessMask = VkAccessFlags.DepthStencilAttachmentWriteBit,
            DstAccessMask = VkAccessFlags.ColorAttachmentWriteBit
                | VkAccessFlags.DepthStencilAttachmentReadBit
                | VkAccessFlags.DepthStencilAttachmentWriteBit,
        };

        return graphics.Device.CreateRenderPass(
            new VkRenderPassCreateInfo
            {
                AttachmentCount = 3,
                Attachments = attachments,
                SubpassCount = 1,
                Subpasses = &subpass,
                DependencyCount = 1,
                Dependencies = &dependency,
            },
            null
        );
    }

    public void Dispose()
    {
        var device = _graphics.Device;
        for (var i = 0; i < Images.Length; i++)
        {
            device.DestroySemaphore(RenderFinished[i], null);
            device.DestroyFramebuffer(Framebuffers[i], null);
            device.DestroyImageView(_views[i], null);
        }

        foreach (var (image, memory, view) in _targets)
        {
            device.DestroyImageView(view, null);
            _graphics.Allocator.DestroyImage(image, memory);
        }

        device.DestroySwapchainKHR(Handle, null);
    }

    private VkImageView CreateTarget(VkFormat format, VkImageUsageFlags usage, VkImageAspectFlags aspect)
    {
        GraphicsDevice.Check(_graphics.Allocator.CreateImage(
            new VkImageCreateInfo
            {
                ImageType = VkImageType._2D,
                Format = format,
                Extent = new VkExtent3D { Width = Extent.Width, Height = Extent.Height, Depth = 1 },
                MipLevels = 1,
                ArrayLayers = 1,
                Samples = Samples,
                Usage = usage,
            },
            new VmaAllocationCreateInfo { Usage = VmaMemoryUsage.Auto },
            out var image, out var memory, out _
        ));
        var view = CreateView(image, format, aspect);
        _targets.Add((image, memory, view));
        return view;
    }

    private VkImageView CreateView(VkImage image, VkFormat format, VkImageAspectFlags aspect) =>
        _graphics.Device.CreateImageView(
            new VkImageViewCreateInfo
            {
                Image = image,
                ViewType = VkImageViewType._2D,
                Format = format,
                SubresourceRange = new VkImageSubresourceRange { AspectMask = aspect, LevelCount = 1, LayerCount = 1 },
            },
            null
        );
}
