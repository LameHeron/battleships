namespace Battleships.Core;

/// <summary>
/// The other side of a match. The computer player and a remote player both implement this,
/// so the match does not know which one it is playing against.
/// </summary>
public interface IOpponent
{
    /// <summary>Fires at the opponent's board and returns what they answer.</summary>
    Task<ShotResult> ReceiveShotAsync(Coordinate target, CancellationToken cancellationToken);

    /// <summary>Waits for the opponent to choose a cell on our board.</summary>
    Task<Coordinate> ChooseShotAsync(CancellationToken cancellationToken);

    /// <summary>Tells the opponent how their last shot ended.</summary>
    Task ReportShotAsync(Coordinate target, ShotResult result, CancellationToken cancellationToken);

    /// <summary>After the match, shows where the opponent's ships were.</summary>
    Task<PlayerBoard> RevealAsync(CancellationToken cancellationToken);
}
