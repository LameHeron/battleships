namespace Battleships.Core;

/// <summary>
/// Shoots at the cell that the most possible ship positions cover. After a hit it only counts
/// positions that include the hit cells, so it finishes the ship before looking for another.
/// It uses only what a human player would know.
/// </summary>
public sealed class ComputerOpponent(PlayerBoard board, Random random) : IOpponent
{
    private readonly TargetBoard _target = new();

    public Task<ShotResult> ReceiveShotAsync(Coordinate target, CancellationToken cancellationToken) =>
        Task.FromResult(board.ReceiveShot(target));

    public Task<Coordinate> ChooseShotAsync(CancellationToken cancellationToken) =>
        Task.FromResult(ChooseShot());

    public Task ReportShotAsync(Coordinate target, ShotResult result, CancellationToken cancellationToken)
    {
        _target.Record(target, result);
        return Task.CompletedTask;
    }

    public Task<PlayerBoard> RevealAsync(CancellationToken cancellationToken) => Task.FromResult(board);

    private Coordinate ChooseShot()
    {
        // Ships never touch, so all open hits belong to one ship.
        var hits = AllCells().Where(cell => _target[cell] == TargetCell.Hit).ToArray();
        var scores = new Dictionary<Coordinate, int>();

        foreach (var length in _target.Afloat)
        foreach (var ship in Ship.AllPositions(length))
        {
            var cells = ship.Cells().ToArray();
            if (!cells.All(cell => _target[cell] is TargetCell.Unknown or TargetCell.Hit) || hits.Except(cells).Any())
                continue;
            foreach (var cell in cells)
                if (_target.CanShoot(cell))
                    scores[cell] = scores.GetValueOrDefault(cell) + 1;
        }

        if (scores.Count == 0)
            throw new InvalidOperationException("No possible ship position is left");

        var best = scores.Values.Max();
        var choices = scores.Where(score => score.Value == best).Select(score => score.Key).ToArray();
        return choices[random.Next(choices.Length)];
    }

    private static IEnumerable<Coordinate> AllCells() =>
        from row in Enumerable.Range(0, GameRules.BoardSize)
        from column in Enumerable.Range(0, GameRules.BoardSize)
        select new Coordinate(column, row);
}
