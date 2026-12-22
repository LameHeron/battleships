namespace Battleships.Core;

/// <summary>One side's own sea: its ships and the shots fired at them.</summary>
public sealed class PlayerBoard
{
    private readonly List<Ship> _ships = [];
    private readonly HashSet<Coordinate> _shots = [];

    public IReadOnlyList<Ship> Ships => _ships;
    public IReadOnlySet<Coordinate> Shots => _shots;

    /// <summary>Ship lengths that still have to be placed.</summary>
    public IReadOnlyList<int> LengthsToPlace
    {
        get
        {
            var lengths = GameRules.Fleet.ToList();
            foreach (var ship in _ships)
                lengths.Remove(ship.Length);
            return lengths;
        }
    }

    public bool IsReady => _ships.Count == GameRules.Fleet.Count;
    public bool IsDefeated => IsReady && _ships.All(IsSunk);

    public bool CanPlace(Ship ship) =>
        _shots.Count == 0
        && LengthsToPlace.Contains(ship.Length)
        && ship.Cells().All(cell =>
            cell.IsInside(GameRules.BoardSize)
            && ShipAt(cell) is null
            && cell.Neighbours(GameRules.BoardSize).All(neighbour => ShipAt(neighbour) is null));

    public void Place(Ship ship)
    {
        if (!CanPlace(ship))
            throw new InvalidOperationException($"Cannot place {ship}");
        _ships.Add(ship);
    }

    /// <summary>Takes a ship back off the board, before the match starts.</summary>
    public bool Remove(Ship ship) => _shots.Count == 0 && _ships.Remove(ship);

    public Ship? ShipAt(Coordinate cell) => _ships.Find(ship => ship.Cells().Contains(cell));

    public bool IsSunk(Ship ship) => ship.Cells().All(_shots.Contains);

    public ShotResult ReceiveShot(Coordinate target)
    {
        if (!IsReady)
            throw new InvalidOperationException("The fleet is not fully placed");
        if (!target.IsInside(GameRules.BoardSize))
            throw new ArgumentOutOfRangeException(nameof(target), target, "Outside the board");
        if (!_shots.Add(target))
            throw new InvalidOperationException($"{target} was already shot at");

        return ShipAt(target) is not { } ship ? ShotResult.Miss
            : IsSunk(ship) ? ShotResult.Sunk
            : ShotResult.Hit;
    }

    /// <summary>A full fleet in a random valid arrangement.</summary>
    public static PlayerBoard CreateRandom(Random random)
    {
        while (true)
        {
            var board = new PlayerBoard();
            foreach (var length in GameRules.Fleet)
            {
                var options = Ship.AllPositions(length).Where(board.CanPlace).ToArray();
                if (options.Length == 0)
                    break; // The ships so far leave no room, so start again.
                board.Place(options[random.Next(options.Length)]);
            }

            if (board.IsReady)
                return board;
        }
    }
}
