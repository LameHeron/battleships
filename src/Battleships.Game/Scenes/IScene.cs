using Battleships.Core;
using Battleships.Engine.Platform;
using Battleships.Game.Presentation;

namespace Battleships.Game.Scenes;

public interface IScene
{
    /// <summary>The boards the camera has to show.</summary>
    IReadOnlyList<Side> VisibleSides { get; }

    void Update(FrameInput input, SeaView view, float seconds);

    void Draw(SeaView view);

    /// <summary>Draws text and buttons. Returns the scene for the next frame, usually this one.</summary>
    IScene DrawUi(SeaView view);
}
