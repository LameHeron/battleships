using System.Runtime.InteropServices;
using System.Text;
using Battleships.Engine.Assets;
using Battleships.Engine.Platform;
using Brutal.ImGuiApi;
using Brutal.ImGuiApi.Backends;
using Brutal.Numerics;
using Brutal.ShaderCApi;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Abstractions;
using Brutal.VulkanApi.Vma;

namespace Battleships.Engine.Rendering;

/// <summary>
/// Draws one frame at a time: <see cref="BeginFrame"/>, any number of <see cref="Draw"/> and ImGui
/// calls, then <see cref="EndFrame"/>.
/// </summary>
public sealed class Renderer : IDisposable
{
    private static readonly float4 Sky = new(0.735f, 0.842f, 0.907f, 1);

    // Must match assets/content/shaders/scene.glsl. Vulkan guarantees room for exactly 128 bytes.
    [StructLayout(LayoutKind.Sequential)]
    private struct PushConstants
    {
        public float4x4 ViewProjection;
        public float4 PositionYaw;
        public float4 ScaleTime;
        public float4 Color;
        public float4 Camera;
    }

    private readonly GameWindow _window;
    private readonly GraphicsDevice _graphics;
    private readonly VkSurfaceFormatKHR _format;
    private readonly VkRenderPass _renderPass;
    private readonly VkPipelineLayout _pipelineLayout;
    private readonly VkCommandPool _commandPool;
    private readonly CommandBuffer _commands;
    private readonly VkSemaphore _imageAvailable;
    private readonly VkFence _frameDone;
    private readonly List<Mesh> _meshes = [];
    private readonly List<Material> _materials = [];
    private readonly List<Image> _images = [];
    private readonly ImGuiContextPtr _ui;
    private readonly GlfwBackend _uiInput;
    private readonly VulkanBackend _uiRenderer;

    private Swapchain _swapchain;
    private int2 _size;
    private int _image;
    private Material? _boundMaterial;
    private PushConstants _constants;
    private string? _screenshotPath;

    public Renderer(GameWindow window)
    {
        _window = window;
        _graphics = new GraphicsDevice(window);
        var device = _graphics.Device;

        _format = Swapchain.ChooseFormat(_graphics);
        _renderPass = Swapchain.CreateRenderPass(_graphics, _format.Format);
        _size = window.Handle.FramebufferSize;
        _swapchain = new Swapchain(_graphics, _format, _renderPass, _size);

        _pipelineLayout = device.CreatePipelineLayout(
            [],
            [
                new VkPushConstantRange
                {
                    StageFlags = VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit,
                    Size = new Brutal.ByteSize32((uint)Marshal.SizeOf<PushConstants>()),
                },
            ],
            null
        );
        _commandPool = device.CreateCommandPool(
            new VkCommandPoolCreateInfo
            {
                QueueFamilyIndex = _graphics.QueueFamily,
                Flags = VkCommandPoolCreateFlags.ResetCommandBufferBit,
            },
            null
        );
        _commands = device.AllocateCommandBuffer(
            new VkCommandBufferAllocateInfo { CommandPool = _commandPool, Level = VkCommandBufferLevel.Primary }
        );
        _imageAvailable = device.CreateSemaphore(new VkSemaphoreCreateInfo(), null);
        _frameDone = device.CreateFence(VkFenceCreateFlags.SignaledBit, null);

        _ui = ImGui.CreateContext();
        ImGui.GetIO().IniFilename = null;
        _uiInput = new GlfwBackend(window.Handle, GlfwBackend.ClientApi.Vulkan);
        _uiRenderer = new VulkanBackend(
            new VulkanBackend.CreateInfo
            {
                Device = device,
                GraphicsQueue = _graphics.Queue,
                RenderPass = _renderPass,
                MinImageCount = 2,
                ImageCount = Math.Max(2, _swapchain.Images.Length),
                SampleCount = Swapchain.Samples,
                DescriptorPoolSize = 16,
            }
        );
    }

    public float AspectRatio => (float)_swapchain.Extent.Width / _swapchain.Extent.Height;

    /// <summary>The time that the shaders see.</summary>
    public float Seconds => _constants.ScaleTime.W;

    public Mesh CreateMesh(ReadOnlySpan<Vertex> vertices)
    {
        var (buffer, memory) = _graphics.CreateBuffer(vertices, VkBufferUsageFlags.VertexBufferBit);
        var mesh = new Mesh(buffer, memory, vertices.Length);
        _meshes.Add(mesh);
        return mesh;
    }

    /// <summary>Loads a PNG file from the game's assets to draw with ImGui.</summary>
    public Image LoadImage(string path)
    {
        var image = new Image(_graphics, _uiRenderer, _commandPool, ContentPath.Resolve(path));
        _images.Add(image);
        return image;
    }

    /// <summary>Compiles shaders/{name}.vert and shaders/{name}.frag from the game's assets.</summary>
    public unsafe Material LoadMaterial(string name, bool transparent = false)
    {
        var device = _graphics.Device;
        using var stages = new ShaderStages(
            device,
            [
                Presets.ShaderStage.Vertex(CompileShader($"shaders/{name}.vert", ShaderKind.VertexShader)),
                Presets.ShaderStage.Fragment(CompileShader($"shaders/{name}.frag", ShaderKind.FragmentShader)),
            ],
            null
        );

        var vertexInput = new VertexInput(1, 2).AddBindingWithAttributes<Vertex>(0, 0, VkVertexInputRate.Vertex);
        var viewport = new VkPipelineViewportStateCreateInfo { ViewportCount = 1, ScissorCount = 1 };
        var multisample = new VkPipelineMultisampleStateCreateInfo { RasterizationSamples = Swapchain.Samples };
        var dynamicStates = stackalloc VkDynamicState[] { VkDynamicState.Viewport, VkDynamicState.Scissor };
        var dynamic = new VkPipelineDynamicStateCreateInfo { DynamicStateCount = 2, DynamicStates = dynamicStates };

        var pipeline = device.CreateGraphicsPipeline(
            VkPipelineCache.NullHandle,
            new VkGraphicsPipelineCreateInfo
            {
                StageCount = stages.Count,
                Stages = stages,
                VertexInputState = vertexInput,
                InputAssemblyState = Presets.InputAssembly.TriangleList,
                ViewportState = &viewport,
                RasterizationState = Presets.Rasterization.Fill.CullNone,
                MultisampleState = &multisample,
                DepthStencilState = transparent
                    ? Presets.DepthStencil.DepthTestNoWrite
                    : Presets.DepthStencil.DepthTestWrite,
                ColorBlendState = transparent ? Presets.BlendState.BlendColorAlpha : Presets.BlendState.BlendNone,
                DynamicState = &dynamic,
                Layout = _pipelineLayout,
                RenderPass = _renderPass,
            },
            null
        );

        var material = new Material(pipeline);
        _materials.Add(material);
        return material;
    }

    /// <summary>Starts a frame. When it returns false there is nothing to draw on, so skip the frame.</summary>
    public unsafe bool BeginFrame(Camera camera)
    {
        var device = _graphics.Device;
        device.WaitForFence(_frameDone, -1);

        var size = _window.Handle.FramebufferSize;
        if (size.X <= 0 || size.Y <= 0)
            return false;
        if (size != _size && !Rebuild(size))
            return false;

        try
        {
            device.AcquireNextImageKHR(_swapchain.Handle, -1, _imageAvailable, VkFence.NullHandle, out _image);
        }
        catch (VkResultError error) when (error.Result == VkResult.ErrorOutOfDateKHR)
        {
            Rebuild(size);
            return false;
        }

        device.ResetFences([_frameDone]);
        _commands.Reset();
        _commands.Begin(VkCommandBufferUsageFlags.OneTimeSubmitBit);

        var clear = stackalloc VkClearValue[2];
        clear[0].Color = new VkClearColorValue { Float32 = Sky };
        clear[1].DepthStencil = new VkClearDepthStencilValue { Depth = 1 };
        var extent = _swapchain.Extent;
        _commands.BeginRenderPass(
            new VkRenderPassBeginInfo
            {
                RenderPass = _renderPass,
                Framebuffer = _swapchain.Framebuffers[_image],
                RenderArea = new VkRect2D(extent),
                ClearValueCount = 2,
                ClearValues = clear,
            },
            VkSubpassContents.Inline
        );

        // A negative height makes Y point up, as in the camera's matrices.
        _commands.SetViewport(
            0,
            [new VkViewport { Y = extent.Height, Width = extent.Width, Height = -extent.Height, MaxDepth = 1 }]
        );
        _commands.SetScissor(0, [new VkRect2D(extent)]);

        camera.AspectRatio = AspectRatio;
        _constants.ViewProjection = camera.ViewProjection;
        _constants.Camera = new float4(camera.Position, 1);
        _constants.ScaleTime.W = (float)_window.Time;
        _boundMaterial = null;

        _uiInput.NewFrame();
        _uiRenderer.NewFrame();
        ImGui.NewFrame();
        ImString.SharedStorage.Reset();
        return true;
    }

    public void Draw(Mesh mesh, Material material, float3 position, float3 scale, float4 color, float yaw = 0)
    {
        if (_boundMaterial != material)
            _commands.BindPipeline(VkPipelineBindPoint.Graphics, material.Pipeline);
        _boundMaterial = material;

        _constants.PositionYaw = new float4(position, yaw);
        _constants.ScaleTime = new float4(scale, _constants.ScaleTime.W);
        _constants.Color = color;
        _commands.PushConstants(
            _pipelineLayout,
            VkShaderStageFlags.VertexBit | VkShaderStageFlags.FragmentBit,
            0,
            MemoryMarshal.AsBytes(new ReadOnlySpan<PushConstants>(in _constants))
        );
        _commands.BindVertexBuffer(0, mesh.Buffer);
        _commands.Draw(mesh.VertexCount, 1, 0, 0);
    }

    /// <summary>Saves the frame that is being drawn as a PNG file.</summary>
    public void SaveScreenshot(string path) => _screenshotPath = path;

    public unsafe void EndFrame()
    {
        ImGui.Render();
        _uiRenderer.RenderDrawData(ImGui.GetDrawData(), _commands);
        _commands.EndRenderPass();
        var screenshot = _screenshotPath is null ? null : new Screenshot(_graphics, _commands, _swapchain, _image);
        _commands.End();

        var finished = _swapchain.RenderFinished[_image];
        _graphics.Queue.Submit(
            [_imageAvailable],
            [VkPipelineStageFlags.ColorAttachmentOutputBit],
            [_commands],
            [finished],
            _frameDone
        );

        if (screenshot is not null)
        {
            _graphics.Device.WaitForFence(_frameDone, -1);
            screenshot.Save(_screenshotPath!, _format.Format);
            _screenshotPath = null;
        }

        var swapchain = _swapchain.Handle;
        var image = _image;
        try
        {
            _graphics.Queue.PresentKHR(
                new VkPresentInfoKHR
                {
                    WaitSemaphoreCount = 1,
                    WaitSemaphores = &finished,
                    SwapchainCount = 1,
                    Swapchains = &swapchain,
                    ImageIndices = &image,
                }
            );
        }
        catch (VkResultError error) when (error.Result == VkResult.ErrorOutOfDateKHR)
        {
            Rebuild(_window.Handle.FramebufferSize);
        }
    }

    public void Dispose()
    {
        var device = _graphics.Device;
        device.WaitIdle();

        foreach (var image in _images)
            image.Dispose();
        _uiRenderer.Dispose();
        _uiInput.Dispose();
        ImGui.DestroyContext(_ui);

        foreach (var mesh in _meshes)
            _graphics.Allocator.DestroyBuffer(mesh.Buffer, mesh.Memory);
        foreach (var material in _materials)
            device.DestroyPipeline(material.Pipeline, null);
        device.DestroyFence(_frameDone, null);
        device.DestroySemaphore(_imageAvailable, null);
        device.DestroyCommandPool(_commandPool, null);
        device.DestroyPipelineLayout(_pipelineLayout, null);
        _swapchain.Dispose();
        device.DestroyRenderPass(_renderPass, null);
        _graphics.Dispose();
    }

    private bool Rebuild(int2 size)
    {
        if (size.X <= 0 || size.Y <= 0)
            return false;
        _graphics.Device.WaitIdle();
        _swapchain.Dispose();
        _swapchain = new Swapchain(_graphics, _format, _renderPass, size);
        _size = size;
        return true;
    }

    private unsafe VkShaderModule CompileShader(string path, ShaderKind kind)
    {
        // Every scene shader starts with the shared declarations, right after its #version line.
        var source = File.ReadAllText(ContentPath.Resolve(path));
        var shared = File.ReadAllText(ContentPath.Resolve("shaders/scene.glsl"));
        var firstLine = source.IndexOf('\n') + 1;
        var glsl = Encoding.UTF8.GetBytes($"{source[..firstLine]}{shared}\n#line 2\n{source[firstLine..]}");

        using var compiler = ShaderC.CreateCompiler();
        using var options = ShaderC.CreateCompilerOptions();
        using var spirv = compiler.Compile(glsl, kind, Encoding.UTF8.GetBytes(path + '\0'), "main"u8, options);
        return ShaderModuleExtensions.FromSpirv(
            _graphics.Device, new ReadOnlySpan<byte>(spirv.GetBytes(), (int)spirv.GetLength()), null);
    }
}
