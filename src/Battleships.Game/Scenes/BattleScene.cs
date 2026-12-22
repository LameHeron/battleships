using Battleships.Core;
using Battleships.Engine.Platform;
using Battleships.Game.Presentation;
using Battleships.Game.Ui;

namespace Battleships.Game.Scenes;

/// <summary>
/// The match itself. An opponent's answer may take time, so the scene keeps drawing while it waits
/// and never blocks.
/// </summary>
public sealed class BattleScene : IScene
{
    private const float FlightSeconds = 0.7f;
    private const float AimSeconds = 0.6f;

    private readonly BattleMatch _match;
    private readonly Random _random;

    // The board that is being shot at, the cell, and how far the shell has flown (0 to 1).
    private (Side Side, Coordinate Cell, float Progress)? _shell;
    private Task<ShotResult>? _playerShot;
    private Task<(Coordinate Target, ShotResult Result)>? _opponentShot;
    private Coordinate? _aimed;
    private float _pause = AimSeconds;
    private string _news = "";

    public BattleScene(PlayerBoard board, IOpponent opponent, Random random)
    {
        _match = new BattleMatch(board, opponent, random.Next(2) == 0 ? Side.Player : Side.Opponent);
        _random = random;
    }

    public IReadOnlyList<Side> VisibleSides { get; } = [Side.Player, Side.Opponent];

    public BattleMatch Match => _match;

    /// <summary>True when nothing is flying and it is the player's turn.</summary>
    public bool CanShoot =>
        _shell is null && _playerShot is null && _opponentShot is null
        && _match.Winner is null && _match.Turn == Side.Player;

    public void Update(FrameInput input, SeaView view, float seconds)
    {
        _aimed = null;

        if (_shell is { } shell)
        {
            var progress = shell.Progress + seconds / FlightSeconds;
            _shell = progress < 1 ? shell with { Progress = progress } : null;
            if (_shell is null)
                Land(shell.Side, shell.Cell);
            return;
        }

        if (_playerShot is { IsCompleted: true } playerShot)
        {
            _playerShot = null;
            _news = Describe(playerShot.GetAwaiter().GetResult(), "You");
        }

        if (_match.Winner is not null || _playerShot is not null)
            return;

        if (_match.Turn == Side.Player)
        {
            if (view.CellAt(input.Pointer, Side.Opponent) is not { } cell || !_match.Target.CanShoot(cell))
                return;
            _aimed = cell;
            if (input.Select)
                _shell = (Side.Opponent, cell, 0);
            return;
        }

        if (_opponentShot is null)
        {
            _pause -= seconds;
            if (_pause > 0)
                return;
            _pause = AimSeconds;
            _opponentShot = _match.WaitForOpponentAsync();
        }

        if (_opponentShot.IsCompleted)
            _shell = (Side.Player, _opponentShot.GetAwaiter().GetResult().Target, 0);
    }

    public void Draw(SeaView view)
    {
        view.DrawBoard(Side.Player);
        view.DrawBoard(Side.Opponent);

        // The match already knows the result of a shell in the air. Keep it hidden until it lands.
        Coordinate? incoming = _shell is { Side: Side.Player } flying ? flying.Cell : null;

        foreach (var ship in _match.Board.Ships)
            view.DrawShip(Side.Player, ship,
                sunk: _match.Board.IsSunk(ship) && !(incoming is { } cell && ship.Cells().Contains(cell)));
        foreach (var shot in _match.Board.Shots)
            if (shot != incoming)
                view.DrawShot(Side.Player, shot, hit: _match.Board.ShipAt(shot) is not null);

        foreach (var ship in _match.Target.SunkShips)
            view.DrawShip(Side.Opponent, ship, sunk: true);
        for (var row = 0; row < GameRules.BoardSize; row++)
        for (var column = 0; column < GameRules.BoardSize; column++)
        {
            var cell = new Coordinate(column, row);
            if (_match.Target[cell] is TargetCell.Hit or TargetCell.Sunk or TargetCell.Miss)
                view.DrawShot(Side.Opponent, cell, hit: _match.Target[cell] != TargetCell.Miss);
        }

        if (_aimed is { } aimed)
            view.DrawHighlight(Side.Opponent, aimed, Palette.Aim);
        if (_shell is { } shell)
            view.DrawShell(shell.Side, shell.Cell, shell.Progress);

        // Cells that cannot hold a ship are only dimmed, so draw these see-through marks last.
        for (var row = 0; row < GameRules.BoardSize; row++)
        for (var column = 0; column < GameRules.BoardSize; column++)
            if (_match.Target[new Coordinate(column, row)] == TargetCell.Empty)
                view.DrawHighlight(Side.Opponent, new Coordinate(column, row), Palette.Ruled);
    }

    public IScene DrawUi(SeaView view)
    {
        view.DrawLabels(Side.Player);
        view.DrawLabels(Side.Opponent);

        var winner = _shell is null ? _match.Winner : null;
        Hud.Title(
            winner switch
            {
                Side.Player => "Victory!",
                Side.Opponent => "Defeat",
                _ when _shell is { Side: Side.Opponent } || _playerShot is not null => "Fire!",
                _ when _shell is { Side: Side.Player } => "Incoming!",
                _ => _match.Turn == Side.Player ? "Your turn" : "The enemy is aiming",
            },
            winner switch
            {
                Side.Player => "The enemy fleet is sunk",
                Side.Opponent => "Your fleet is sunk",
                _ => _news.Length > 0 ? _news : "Click a cell on the right board to shoot",
            });
        view.DrawCaption(Side.Player, "Your fleet");
        view.DrawCaption(Side.Opponent, $"Enemy fleet: {_match.Target.Afloat.Count} afloat");

        IScene next = this;
        if (winner is not null)
        {
            if (Hud.BeginButtons() && Hud.Button("Play again"))
                next = new PlacementScene(_random);
            Hud.EndButtons();
        }

        return next;
    }

    private void Land(Side side, Coordinate cell)
    {
        if (side == Side.Opponent)
        {
            _playerShot = _match.FireAsync(cell);
            return;
        }

        _news = Describe(_opponentShot!.GetAwaiter().GetResult().Result, "The enemy");
        _opponentShot = null;
    }

    private static string Describe(ShotResult result, string who) =>
        result switch
        {
            ShotResult.Miss => $"{who} missed",
            ShotResult.Hit => $"{who} hit a ship and shoot{(who == "You" ? "" : "s")} again",
            _ => $"{who} sank a ship and shoot{(who == "You" ? "" : "s")} again",
        };
}
