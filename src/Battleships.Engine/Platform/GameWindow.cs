using Battleships.Engine.Assets;
using Brutal.GlfwApi;
using Brutal.Numerics;
using Brutal.StbApi;
using Brutal.VulkanApi;

namespace Battleships.Engine.Platform;

/// <summary>Owns GLFW, the game window and its input. The renderer attaches Vulkan to it.</summary>
public sealed class GameWindow : IDisposable
{
    private bool _select;
    private bool _alternate;

    public GameWindow(string title, int width, int height)
    {
        // GLFW does not search Homebrew's folder on macOS, so give it the loader that BRUTAL found.
        unsafe
        {
            Glfw.PInvoke.InitVulkanLoader((nint)Vulkan.GetInstanceProcAddr.Invoke);
        }

        if (!Glfw.Init())
        {
            var code = Glfw.GetError(out var message);
            throw new InvalidOperationException($"Failed to initialize GLFW: {code}, {message}");
        }

        try
        {
            unsafe
            {
                if (Glfw.GetRequiredInstanceExtensions(out _) == null)
                    throw new InvalidOperationException("Vulkan cannot draw to a window on this computer");
            }

            Glfw.WindowHint(GlfwWindowHint.ClientApi, Glfw.Constants.GLFW_NO_API);
            Handle = Glfw.CreateWindow(
                new GlfwWindow.CreateInfo { Title = title, Size = new int2(width, height) }
            );
        }
        catch
        {
            Glfw.Terminate();
            throw;
        }

        // On macOS the icon comes from the application bundle.
        if (!OperatingSystem.IsMacOS())
            SetIcon("branding/icon.png");

        Handle.OnKey += (handle, key, _, action, _) =>
        {
            if (action != GlfwKeyAction.Press)
                return;
            if (key == GlfwKey.Escape)
                handle.ShouldClose = true;
            if (key == GlfwKey.R)
                _alternate = true;
        };
        Handle.OnMouseButton += (_, button, action, _) =>
        {
            if (action != GlfwButtonAction.Press)
                return;
            _select |= button == GlfwMouseButton.Left;
            _alternate |= button == GlfwMouseButton.Right;
        };
    }

    public bool IsOpen => !Handle.ShouldClose;
    public double Time => Glfw.Time;

    internal GlfwWindow Handle { get; }

    /// <summary>Handles window events and returns the input since the last call.</summary>
    public FrameInput PollInput()
    {
        // There is nothing to draw while minimized, so do not spin.
        if (Handle.IsIconified)
            Glfw.WaitEventsTimeout(0.1);
        else
            Glfw.PollEvents();

        var size = Handle.Size;
        var cursor = Handle.CursorPos;
        var pointer = new float2(
            (float)(cursor.X / Math.Max(size.X, 1)), (float)(cursor.Y / Math.Max(size.Y, 1)));
        var input = new FrameInput(pointer, _select, _alternate);
        (_select, _alternate) = (false, false);
        return input;
    }

    private unsafe void SetIcon(string path)
    {
        using var icon = Stb.Load(ContentPath.Resolve(path), 4);
        Handle.SetIcon(1, new GlfwImage { Width = icon.Width, Height = icon.Height, Pixels = icon.Data });
    }

    public void Dispose()
    {
        Handle.Dispose();
        Glfw.Terminate();
    }
}
