namespace Battleships.Core;

public enum Side
{
    Player,
    Opponent,
}

/// <summary>A match seen from the local player's side, against the computer or a remote player.</summary>
public sealed class BattleMatch
{
    private bool _busy;

    public BattleMatch(PlayerBoard board, IOpponent opponent, Side firstTurn)
    {
        if (!board.IsReady)
            throw new ArgumentException("The fleet is not fully placed", nameof(board));
        Board = board;
        Opponent = opponent;
        Turn = firstTurn;
    }

    public PlayerBoard Board { get; }
    internal IOpponent Opponent { get; }
    public TargetBoard Target { get; } = new();
    public Side Turn { get; private set; }

    public Side? Winner =>
        Target.IsDefeated ? Side.Player
        : Board.IsDefeated ? Side.Opponent
        : null;

    /// <summary>The player's shot.</summary>
    public async Task<ShotResult> FireAsync(Coordinate target, CancellationToken cancellationToken = default)
    {
        Begin(Side.Player);
        try
        {
            if (!Target.CanShoot(target))
                throw new InvalidOperationException($"Cannot shoot at {target}");

            var result = await Opponent.ReceiveShotAsync(target, cancellationToken);
            Target.Record(target, result);
            EndShot(result);
            return result;
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Waits for the opponent's shot and applies it to the player's board.</summary>
    public async Task<(Coordinate Target, ShotResult Result)> WaitForOpponentAsync(
        CancellationToken cancellationToken = default
    )
    {
        Begin(Side.Opponent);
        try
        {
            var target = await Opponent.ChooseShotAsync(cancellationToken);
            var result = Board.ReceiveShot(target);
            EndShot(result);
            await Opponent.ReportShotAsync(target, result, cancellationToken);
            return (target, result);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>The opponent's board, once the match is over.</summary>
    public Task<PlayerBoard> RevealOpponentAsync(CancellationToken cancellationToken = default) =>
        Winner is null
            ? throw new InvalidOperationException("The match is not over")
            : Opponent.RevealAsync(cancellationToken);

    private void Begin(Side side)
    {
        if (Winner is not null)
            throw new InvalidOperationException("The match is over");
        if (Turn != side)
            throw new InvalidOperationException($"It is not the turn of {side}");
        if (_busy)
            throw new InvalidOperationException("The previous shot is still in progress");
        _busy = true;
    }

    private void EndShot(ShotResult result)
    {
        if (result == ShotResult.Miss)
            Turn = Turn == Side.Player ? Side.Opponent : Side.Player;
    }
}
