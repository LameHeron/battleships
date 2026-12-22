using Battleships.Core;
using Battleships.Engine.Platform;
using Battleships.Game.Presentation;
using Battleships.Game.Ui;

namespace Battleships.Game.Scenes;

/// <summary>Who made the game and what it is built with.</summary>
public sealed class CreditsScene(PlayerBoard board, Random random) : IScene
{
    public IReadOnlyList<Side> VisibleSides { get; } = [Side.Player];

    public void Update(FrameInput input, SeaView view, float seconds)
    {
    }

    public void Draw(SeaView view)
    {
        view.DrawBoard(Side.Player);
        foreach (var ship in board.Ships)
            view.DrawShip(Side.Player, ship);
    }

    public IScene DrawUi(SeaView view)
    {
        Hud.Title("Credits", "Battleships by LameHeron");
        if (Hud.BeginList("Built with BRUTAL"))
        {
            // The BRUTAL licence requires this notice, word for word.
            Hud.Text("BRUTAL game development framework is Copyright (c) 2024 Ahwoo Limited.");
            Hud.Text("www.ahwoo.com/brutal");
            Hud.Note("Licences of BRUTAL and the libraries it includes are in the game's folder.");
        }

        Hud.EndList();

        IScene next = this;
        if (Hud.BeginButtons() && Hud.Button("Back"))
            next = new PlacementScene(random, board);
        Hud.EndButtons();
        return next;
    }
}
