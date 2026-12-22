using Brutal.Numerics;

namespace Battleships.Engine.Platform;

/// <summary>What the player did since the previous frame.</summary>
/// <param name="Pointer">Mouse position across the window: (0, 0) is top left, (1, 1) is bottom right.</param>
/// <param name="Select">Left click.</param>
/// <param name="Alternate">Right click or the R key.</param>
public readonly record struct FrameInput(float2 Pointer, bool Select, bool Alternate);
