using Brutal.Numerics;

namespace Battleships.Game.Presentation;

/// <summary>Colors before lighting. The shaders work in linear light, so these look darker than on screen.</summary>
internal static class Palette
{
    public static readonly float4 Water = new(0.010f, 0.085f, 0.150f, 1);
    public static readonly float4 Board = new(0.008f, 0.045f, 0.085f, 0.60f);
    public static readonly float4 GridLine = new(0.35f, 0.55f, 0.65f, 1);
    public static readonly float4 Hull = new(0.22f, 0.25f, 0.28f, 1);
    public static readonly float4 Deck = new(0.36f, 0.24f, 0.13f, 1);
    public static readonly float4 Tower = new(0.42f, 0.45f, 0.48f, 1);
    public static readonly float4 Funnel = new(0.35f, 0.05f, 0.03f, 1);
    public static readonly float4 Wreck = new(0.035f, 0.03f, 0.03f, 1);
    public static readonly float4 Flame = new(1.0f, 0.22f, 0.02f, 1);
    public static readonly float4 FlameCore = new(1.0f, 0.65f, 0.10f, 1);
    public static readonly float4 Splash = new(0.85f, 0.92f, 0.95f, 1);
    public static readonly float4 Shell = new(0.02f, 0.02f, 0.02f, 1);
    public static readonly float4 Aim = new(1.0f, 0.75f, 0.10f, 0.60f);
    public static readonly float4 Allowed = new(0.10f, 0.80f, 0.20f, 0.55f);
    public static readonly float4 Forbidden = new(0.90f, 0.08f, 0.05f, 0.60f);
    public static readonly float4 Ruled = new(0.75f, 0.85f, 0.90f, 0.16f);
}
