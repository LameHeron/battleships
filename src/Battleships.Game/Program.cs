using Battleships.Engine.Platform;
using Battleships.Engine.Rendering;
using Battleships.Game;
using Battleships.Game.Presentation;

using var window = new GameWindow("Battleships", 1280, 720);
using var renderer = new Renderer(window);
using var app = new GameApp(
    new SeaView(renderer), renderer.LoadImage("branding/LOGO_BRUTAL_WHT.png"), Random.Shared);

var previous = window.Time;
while (window.IsOpen)
{
    var input = window.PollInput();
    var now = window.Time;
    // A long pause, such as dragging the window, must not make animations jump.
    app.Frame(input, (float)Math.Min(now - previous, 0.1));
    previous = now;
}
