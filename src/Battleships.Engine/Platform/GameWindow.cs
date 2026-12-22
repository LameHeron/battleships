using Brutal.GlfwApi;
using Brutal.Numerics;
using Brutal.VulkanApi;

namespace Battleships.Engine.Platform;

/// <summary>Owns GLFW and the game window. The renderer will attach Vulkan to it.</summary>
public sealed class GameWindow : IDisposable
{
    private readonly GlfwWindow _window;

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
            _window = Glfw.CreateWindow(
                new GlfwWindow.CreateInfo { Title = title, Size = new int2(width, height) }
            );
        }
        catch
        {
            Glfw.Terminate();
            throw;
        }

        _window.OnKey += (handle, key, _, _, _) =>
        {
            if (key == GlfwKey.Escape)
                handle.ShouldClose = true;
        };
    }

    public bool IsOpen => !_window.ShouldClose;

    /// <summary>Handles input, sleeping up to the timeout when there is none.</summary>
    public void WaitForEvents(double timeoutSeconds) => Glfw.WaitEventsTimeout(timeoutSeconds);

    public void Dispose()
    {
        _window.Dispose();
        Glfw.Terminate();
    }
}
