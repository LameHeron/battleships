using Battleships.Engine.Platform;
using Battleships.Engine.Rendering;
using Battleships.Game.Presentation;
using Battleships.Game.Scenes;
using Battleships.Game.Ui;

namespace Battleships.Game;

/// <summary>Runs the current scene and switches to the next one.</summary>
public sealed class GameApp : IDisposable
{
    private readonly SeaView _view;
    private bool _pointerOverUi;

    /// <param name="engineLogo">The BRUTAL logo. Its licence requires showing it before the game.</param>
    public GameApp(SeaView view, Image engineLogo, Random random)
    {
        _view = view;
        Hud.ApplyStyle();
        Scene = new LogoScene(engineLogo, random);
    }

    public IScene Scene { get; private set; }

    public void Frame(FrameInput input, float seconds)
    {
        // A click on a button must not also reach the board behind it.
        if (_pointerOverUi)
            input = input with { Select = false, Alternate = false };

        _view.AimCamera(Scene.VisibleSides);
        Scene.Update(input, _view, seconds);
        if (!_view.Begin())
            return;
        Scene.Draw(_view);
        var next = Scene.DrawUi(_view);
        _pointerOverUi = Hud.IsPointerOverUi;
        _view.End();
        if (next != Scene)
            Dispose();
        Scene = next;
    }

    /// <summary>Lets the current scene close its connection, so that the other player hears about it.</summary>
    public void Dispose() => (Scene as IDisposable)?.Dispose();
}
