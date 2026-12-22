namespace Battleships.Core;

public enum TargetCell
{
    Unknown,

    /// <summary>Shot at and missed.</summary>
    Miss,

    /// <summary>Not shot at, but the rules leave no room for a ship here.</summary>
    Empty,
    Hit,
    Sunk,
}

/// <summary>What one side has learned about the other side's sea.</summary>
public sealed class TargetBoard
{
    private readonly TargetCell[,] _cells = new TargetCell[GameRules.BoardSize, GameRules.BoardSize];
    private readonly List<int> _afloat = [.. GameRules.Fleet];
    private readonly List<Ship> _sunkShips = [];

    public TargetCell this[Coordinate cell] => _cells[cell.Column, cell.Row];

    /// <summary>Lengths of the enemy ships that are not sunk yet.</summary>
    public IReadOnlyList<int> Afloat => _afloat;

    public IReadOnlyList<Ship> SunkShips => _sunkShips;

    public bool IsDefeated => _afloat.Count == 0;

    public bool CanShoot(Coordinate cell) =>
        cell.IsInside(GameRules.BoardSize) && this[cell] == TargetCell.Unknown;

    public void Record(Coordinate target, ShotResult result)
    {
        if (!CanShoot(target))
            throw new InvalidOperationException($"{target} is already known");

        if (result != ShotResult.Sunk)
        {
            Set(target, result == ShotResult.Hit ? TargetCell.Hit : TargetCell.Miss);
            return;
        }

        var ship = ConnectedHits(target);
        if (ship.Any(cell => cell.Row != target.Row) && ship.Any(cell => cell.Column != target.Column))
            throw new InvalidOperationException("The hits do not form a straight ship");
        if (!_afloat.Remove(ship.Count))
            throw new InvalidOperationException($"No ship of length {ship.Count} is left to sink");

        var start = new Coordinate(ship.Min(cell => cell.Column), ship.Min(cell => cell.Row));
        var isVertical = ship.Any(cell => cell.Row != start.Row);
        _sunkShips.Add(new Ship(start, ship.Count, isVertical ? Orientation.Vertical : Orientation.Horizontal));

        foreach (var cell in ship)
            Set(cell, TargetCell.Sunk);
        foreach (var cell in ship.SelectMany(cell => cell.Neighbours(GameRules.BoardSize)))
            if (this[cell] == TargetCell.Unknown)
                Set(cell, TargetCell.Empty);
    }

    private void Set(Coordinate cell, TargetCell value) => _cells[cell.Column, cell.Row] = value;

    private HashSet<Coordinate> ConnectedHits(Coordinate last)
    {
        HashSet<Coordinate> ship = [last];
        var queue = new Queue<Coordinate>(ship);
        while (queue.TryDequeue(out var cell))
            foreach (var next in cell.Neighbours(GameRules.BoardSize))
                if (this[next] == TargetCell.Hit && ship.Add(next))
                    queue.Enqueue(next);
        return ship;
    }
}
