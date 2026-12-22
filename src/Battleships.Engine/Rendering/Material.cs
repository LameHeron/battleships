using Brutal.VulkanApi;

namespace Battleships.Engine.Rendering;

/// <summary>A pair of shaders. Load it with <see cref="Renderer.LoadMaterial"/>, which also frees it.</summary>
public sealed class Material
{
    internal Material(VkPipeline pipeline) => Pipeline = pipeline;

    internal VkPipeline Pipeline { get; }
}
