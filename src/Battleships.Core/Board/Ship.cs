namespace Battleships.Core;

public enum Orientation
{
    Horizontal,
    Vertical,
}

/// <summary>A straight ship. <paramref name="Start"/> is its left or top cell.</summary>
public sealed record Ship(Coordinate Start, int Length, Orientation Orientation)
{
    public IEnumerable<Coordinate> Cells()
    {
        for (var i = 0; i < Length; i++)
            yield return Orientation == Orientation.Horizontal
                ? Start with { Column = Start.Column + i }
                : Start with { Row = Start.Row + i };
    }

    /// <summary>Every position a ship of this length can take on an empty board.</summary>
    public static IEnumerable<Ship> AllPositions(int length)
    {
        // A one-cell ship looks the same both ways, so count it once.
        Orientation[] orientations =
            length == 1 ? [Orientation.Horizontal] : [Orientation.Horizontal, Orientation.Vertical];

        foreach (var orientation in orientations)
        for (var row = 0; row < GameRules.BoardSize; row++)
        for (var column = 0; column < GameRules.BoardSize; column++)
        {
            var ship = new Ship(new Coordinate(column, row), length, orientation);
            if (ship.Cells().Last().IsInside(GameRules.BoardSize))
                yield return ship;
        }
    }
}
