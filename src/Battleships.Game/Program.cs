using Battleships.Engine.Platform;

using var window = new GameWindow("Battleships", 1280, 720);

while (window.IsOpen)
    window.WaitForEvents(1.0 / 60);
