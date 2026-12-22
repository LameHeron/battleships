using Battleships.Core;
using Battleships.Engine.Platform;
using Battleships.Game.Presentation;
using Battleships.Game.Ui;

namespace Battleships.Game.Scenes;

/// <summary>The player arranges the fleet: shuffles it, or picks ships up and puts them down.</summary>
public sealed class PlacementScene(Random random, PlayerBoard? board = null) : IScene
{
    private PlayerBoard _board = board ?? PlayerBoard.CreateRandom(random);
    private Ship? _held;
    private bool _heldIsOverBoard;

    public IReadOnlyList<Side> VisibleSides { get; } = [Side.Player];

    public PlayerBoard Board => _board;

    public void Update(FrameInput input, SeaView view, float seconds)
    {
        var cell = view.CellAt(input.Pointer, Side.Player);

        if (_held is null)
        {
            if (input.Select && cell is { } picked && _board.ShipAt(picked) is { } ship)
            {
                _board.Remove(ship);
                _held = ship;
                _heldIsOverBoard = true;
            }

            return;
        }

        if (input.Alternate)
            _held = _held with
            {
                Orientation = _held.Orientation == Orientation.Horizontal
                    ? Orientation.Vertical
                    : Orientation.Horizontal,
            };

        _heldIsOverBoard = cell is not null;
        if (cell is { } start)
            _held = KeepOnBoard(_held with { Start = start });

        if (input.Select && _heldIsOverBoard && _board.CanPlace(_held))
        {
            _board.Place(_held);
            _held = null;
        }
    }

    public void Draw(SeaView view)
    {
        view.DrawBoard(Side.Player);
        foreach (var ship in _board.Ships)
            view.DrawShip(Side.Player, ship);

        if (_held is null || !_heldIsOverBoard)
            return;
        var fits = _board.CanPlace(_held);
        view.DrawShip(Side.Player, _held, lift: 0.35f);
        foreach (var cell in _held.Cells())
            view.DrawHighlight(Side.Player, cell, fits ? Palette.Allowed : Palette.Forbidden);
    }

    public IScene DrawUi(SeaView view)
    {
        view.DrawLabels(Side.Player);
        Hud.Title("Place your fleet", _held is null
            ? "Click a ship to move it, or shuffle the fleet"
            : "Click to put the ship down, right click or R to turn it");

        IScene next = this;
        if (Hud.BeginButtons())
        {
            if (Hud.Button("Shuffle"))
            {
                _board = PlayerBoard.CreateRandom(random);
                _held = null;
            }

            if (Hud.Button("Play the computer", enabled: _board.IsReady))
            {
                var computer = new ComputerOpponent(PlayerBoard.CreateRandom(random), random);
                var firstTurn = random.Next(2) == 0 ? Side.Player : Side.Opponent;
                next = new BattleScene(new BattleMatch(_board, computer, firstTurn), random);
            }

            if (Hud.Button("Local network", enabled: _board.IsReady))
                next = new LobbyScene(_board, random);

            if (Hud.Button("Internet", enabled: _board.IsReady))
                next = new InternetScene(_board, random);

            if (Hud.Button("Credits"))
                next = new CreditsScene(_board, random);
        }

        Hud.EndButtons();
        return next;
    }

    private static Ship KeepOnBoard(Ship ship)
    {
        var limit = GameRules.BoardSize - ship.Length;
        return ship with
        {
            Start = ship.Orientation == Orientation.Horizontal
                ? ship.Start with { Column = Math.Min(ship.Start.Column, limit) }
                : ship.Start with { Row = Math.Min(ship.Start.Row, limit) },
        };
    }
}
