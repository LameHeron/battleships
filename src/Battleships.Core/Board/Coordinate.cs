namespace Battleships.Core;

/// <summary>A cell on a square board, counted from zero.</summary>
public readonly record struct Coordinate(int Column, int Row)
{
    public bool IsInside(int boardSize) =>
        Column >= 0 && Column < boardSize && Row >= 0 && Row < boardSize;
}
