using Brutal.Numerics;

namespace Battleships.Engine.Rendering;

/// <summary>A camera that looks at a point and backs away in narrow windows so the width still fits.</summary>
public sealed class Camera
{
    private const float FieldOfView = 40 * float.Pi / 180;

    public float3 Target { get; set; }

    /// <summary>Direction from the target to the camera.</summary>
    public float3 Direction { get; set; } = float3.UnitY;

    /// <summary>Width and height around the target that must stay visible.</summary>
    public float2 VisibleSize { get; set; } = new(10, 10);

    public float AspectRatio { get; set; } = 1;

    public float3 Position
    {
        get
        {
            var height = Math.Max(VisibleSize.Y, VisibleSize.X / AspectRatio);
            return Target + float3.Normalize(Direction) * (height / 2 / float.Tan(FieldOfView / 2));
        }
    }

    public float4x4 ViewProjection =>
        float4x4.CreateLookAt(Position, Target, float3.UnitY)
        * float4x4.CreatePerspectiveFieldOfView(FieldOfView, AspectRatio, 0.5f, 300f);

    /// <summary>The point on the sea (Y = 0) under a window position from (0, 0) to (1, 1).</summary>
    public float3? PointOnSea(float2 pointer)
    {
        var forward = float3.Normalize(Target - Position);
        var right = float3.Normalize(float3.Cross(forward, float3.UnitY));
        var up = float3.Cross(right, forward);
        var reach = float.Tan(FieldOfView / 2);
        var ray = forward
            + right * ((pointer.X * 2 - 1) * reach * AspectRatio)
            + up * ((1 - pointer.Y * 2) * reach);
        return ray.Y < 0 ? Position - ray * (Position.Y / ray.Y) : null;
    }

    /// <summary>Where a point in the world appears in the window, from (0, 0) to (1, 1).</summary>
    public float2 PointInWindow(float3 point)
    {
        var projected = new float4(point, 1) * ViewProjection;
        return new float2(0.5f + projected.X / projected.W / 2, 0.5f - projected.Y / projected.W / 2);
    }
}
