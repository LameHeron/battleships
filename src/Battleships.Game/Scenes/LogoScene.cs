using Battleships.Core;
using Battleships.Engine.Platform;
using Battleships.Engine.Rendering;
using Battleships.Game.Presentation;
using Battleships.Game.Ui;

namespace Battleships.Game.Scenes;

/// <summary>Shows the BRUTAL logo when the game starts. The licence requires it, so it cannot be skipped.</summary>
public sealed class LogoScene(Image logo, Random random) : IScene
{
    private const float ShownSeconds = 2.5f;
    private const float FadeSeconds = 0.4f;

    private float _seconds;

    public IReadOnlyList<Side> VisibleSides { get; } = [Side.Player];

    public void Update(FrameInput input, SeaView view, float seconds) => _seconds += seconds;

    public void Draw(SeaView view)
    {
    }

    public IScene DrawUi(SeaView view)
    {
        var fade = Math.Min(_seconds, ShownSeconds - _seconds) / FadeSeconds;
        Hud.FullScreenImage(logo, Math.Clamp(fade, 0, 1));
        return _seconds < ShownSeconds ? this : new PlacementScene(random);
    }
}
