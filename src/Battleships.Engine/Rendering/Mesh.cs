using Brutal.Numerics;
using Brutal.VulkanApi;
using Brutal.VulkanApi.Vma;

namespace Battleships.Engine.Rendering;

public readonly record struct Vertex(float3 Position, float3 Normal);

/// <summary>Triangles on the GPU. Create it with <see cref="Renderer.CreateMesh"/>, which also frees it.</summary>
public sealed class Mesh
{
    internal Mesh(VkBuffer buffer, VmaAllocation memory, int vertexCount) =>
        (Buffer, Memory, VertexCount) = (buffer, memory, vertexCount);

    internal VkBuffer Buffer { get; }
    internal VmaAllocation Memory { get; }
    internal int VertexCount { get; }
}
