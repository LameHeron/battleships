using Brutal.Numerics;

namespace Battleships.Engine.Rendering;

/// <summary>Simple shapes built in code. Each is one unit in size, centered on X and Z, unless it says otherwise.</summary>
public static class Shapes
{
    /// <summary>A flat square made of many cells, so that a shader can bend it.</summary>
    public static Vertex[] Grid(int cells)
    {
        var vertices = new List<Vertex>();
        for (var row = 0; row < cells; row++)
        for (var column = 0; column < cells; column++)
        {
            float3 Corner(int x, int z) =>
                new((float)(column + x) / cells - 0.5f, 0, (float)(row + z) / cells - 0.5f);
            AddQuad(vertices, Corner(0, 0), Corner(0, 1), Corner(1, 1), Corner(1, 0));
        }

        return [.. vertices];
    }

    /// <summary>A box standing on Y = 0.</summary>
    public static Vertex[] Box() =>
        Prism([new(-0.5f, -0.5f), new(-0.5f, 0.5f), new(0.5f, 0.5f), new(0.5f, -0.5f)], 1f);

    /// <summary>An upright cylinder standing on Y = 0.</summary>
    public static Vertex[] Cylinder(int sides = 20) => Prism(Circle(sides), 1f);

    /// <summary>An upright cone standing on Y = 0.</summary>
    public static Vertex[] Cone(int sides = 20)
    {
        var vertices = new List<Vertex>();
        var circle = Circle(sides);
        for (var i = 0; i < sides; i++)
        {
            var (a, b) = (circle[i], circle[(i + 1) % sides]);
            AddTriangle(vertices, new float3(0, 1, 0), new float3(a.X, 0, a.Y), new float3(b.X, 0, b.Y));
            AddTriangle(vertices, float3.Zero, new float3(b.X, 0, b.Y), new float3(a.X, 0, a.Y));
        }

        return [.. vertices];
    }

    /// <summary>
    /// A solid with a flat top at Y = 1. The outline lists (X, Z) points in the order that runs
    /// counter-clockwise when seen from above. The bottom is the outline scaled by the taper.
    /// </summary>
    public static Vertex[] Prism(float2[] outline, float bottomTaper)
    {
        var vertices = new List<Vertex>();
        float3 Top(int i) => new(outline[i % outline.Length].X, 1, outline[i % outline.Length].Y);
        float3 Bottom(int i) =>
            new(outline[i % outline.Length].X * bottomTaper, 0, outline[i % outline.Length].Y * bottomTaper);

        for (var i = 0; i < outline.Length; i++)
            AddQuad(vertices, Top(i), Bottom(i), Bottom(i + 1), Top(i + 1));
        for (var i = 1; i < outline.Length - 1; i++)
        {
            AddTriangle(vertices, Top(0), Top(i), Top(i + 1));
            AddTriangle(vertices, Bottom(0), Bottom(i + 1), Bottom(i));
        }

        return [.. vertices];
    }

    private static float2[] Circle(int sides) =>
        [.. Enumerable.Range(0, sides).Select(i =>
        {
            var angle = -i * 2 * float.Pi / sides;
            return new float2(float.Cos(angle), float.Sin(angle)) * 0.5f;
        })];

    private static void AddQuad(List<Vertex> vertices, float3 a, float3 b, float3 c, float3 d)
    {
        AddTriangle(vertices, a, b, c);
        AddTriangle(vertices, a, c, d);
    }

    private static void AddTriangle(List<Vertex> vertices, float3 a, float3 b, float3 c)
    {
        var normal = float3.Normalize(float3.Cross(b - a, c - a));
        vertices.Add(new Vertex(a, normal));
        vertices.Add(new Vertex(b, normal));
        vertices.Add(new Vertex(c, normal));
    }
}
