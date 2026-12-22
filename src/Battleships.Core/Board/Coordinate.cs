namespace Battleships.Core;

/// <summary>A cell on a square board, counted from zero.</summary>
public readonly record struct Coordinate(int Column, int Row)
{
    public bool IsInside(int boardSize) =>
        Column >= 0 && Column < boardSize && Row >= 0 && Row < boardSize;

    /// <summary>The up to eight cells around this one that are on the board.</summary>
    public IEnumerable<Coordinate> Neighbours(int boardSize)
    {
        for (var row = Row - 1; row <= Row + 1; row++)
        for (var column = Column - 1; column <= Column + 1; column++)
        {
            var cell = new Coordinate(column, row);
            if (cell != this && cell.IsInside(boardSize))
                yield return cell;
        }
    }
}
