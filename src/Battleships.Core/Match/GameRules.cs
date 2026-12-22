namespace Battleships.Core;

/// <summary>Classic 10x10 rules: ships may not touch, even diagonally, and a hit earns another shot.</summary>
public static class GameRules
{
    public const int BoardSize = 10;

    /// <summary>Ship lengths, longest first.</summary>
    public static readonly IReadOnlyList<int> Fleet = [4, 3, 3, 2, 2, 2, 1, 1, 1, 1];
}
