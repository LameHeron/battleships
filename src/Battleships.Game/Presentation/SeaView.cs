using Battleships.Core;
using Battleships.Engine.Rendering;
using Battleships.Game.Ui;
using Brutal.Numerics;

namespace Battleships.Game.Presentation;

/// <summary>Turns boards, ships and shots into 3D, and window positions back into cells. A cell is one unit wide.</summary>
public sealed class SeaView
{
    private const float BoardOffset = 6.6f;
    private const float BoardHeight = 0.10f;
    private const float Half = GameRules.BoardSize / 2f;

    private readonly Renderer _renderer;
    private readonly Camera _camera = new();
    private readonly Material _solid;
    private readonly Material _glass;
    private readonly Material _water;
    private readonly Mesh _box;
    private readonly Mesh _tile;
    private readonly Mesh _cylinder;
    private readonly Mesh _cone;
    private readonly Mesh _sea;
    private readonly Dictionary<int, Mesh> _hulls;

    // See-through tiles have to be drawn after everything solid.
    private readonly List<(float3 Position, float3 Scale, float4 Color)> _seeThrough = [];

    public SeaView(Renderer renderer)
    {
        _renderer = renderer;
        _solid = renderer.LoadMaterial("solid");
        _glass = renderer.LoadMaterial("solid", transparent: true);
        _water = renderer.LoadMaterial("water");
        _box = renderer.CreateMesh(Shapes.Box());
        _tile = renderer.CreateMesh(Shapes.Grid(1));
        _cylinder = renderer.CreateMesh(Shapes.Cylinder());
        _cone = renderer.CreateMesh(Shapes.Cone());
        _sea = renderer.CreateMesh(Shapes.Grid(200));
        _hulls = GameRules.Fleet.Distinct().ToDictionary(length => length, length => renderer.CreateMesh(Hull(length)));
    }

    /// <summary>Points the camera at these boards. Call it before asking which cell the mouse is over.</summary>
    public void AimCamera(IReadOnlyList<Side> sides)
    {
        _camera.AspectRatio = _renderer.AspectRatio;
        _camera.Target = new float3(sides.Average(BoardX), 0, 0.2f);
        _camera.Direction = new float3(0, 1.25f, 1);
        _camera.VisibleSize = sides.Count == 1 ? new float2(15, 13.5f) : new float2(30, 13.5f);
    }

    public bool Begin()
    {
        if (!_renderer.BeginFrame(_camera))
            return false;
        _seeThrough.Clear();
        _renderer.Draw(_sea, _water, new float3(0, 0, -20), new float3(160, 1, 160), Palette.Water);
        return true;
    }

    public void End()
    {
        foreach (var (position, scale, color) in _seeThrough)
            _renderer.Draw(_tile, _glass, position, scale, color);
        _renderer.EndFrame();
    }

    public Coordinate? CellAt(float2 pointer, Side side)
    {
        if (_camera.PointOnSea(pointer) is not { } point)
            return null;
        var cell = new Coordinate(
            (int)MathF.Floor(point.X - BoardX(side) + Half), (int)MathF.Floor(point.Z + Half));
        return cell.IsInside(GameRules.BoardSize) ? cell : null;
    }

    /// <summary>The window position of the middle of a cell.</summary>
    public float2 PointerAt(Side side, Coordinate cell) => _camera.PointInWindow(Center(side, cell));

    public void DrawBoard(Side side)
    {
        var x = BoardX(side);
        _seeThrough.Insert(0, (new float3(x, BoardHeight, 0), new float3(10, 1, 10), Palette.Board));
        for (var i = 0; i <= GameRules.BoardSize; i++)
        {
            var width = i is 0 or GameRules.BoardSize ? 0.09f : 0.03f;
            Box(new float3(x - Half + i, BoardHeight, 0), new float3(width, 0.02f, 10 + width), Palette.GridLine);
            Box(new float3(x, BoardHeight, i - Half), new float3(10 + width, 0.02f, width), Palette.GridLine);
        }
    }

    public void DrawShip(Side side, Ship ship, bool sunk = false, float lift = 0)
    {
        var cells = ship.Cells().ToArray();
        var center = (Center(side, cells[0]) + Center(side, cells[^1])) / 2;
        center.Y = sunk ? -0.12f : lift;
        var yaw = ship.Orientation == Orientation.Horizontal ? 0 : -float.Pi / 2;

        void Part(Mesh mesh, float along, float bottom, float3 scale, float4 color)
        {
            var offset = new float3(float.Cos(yaw) * along, bottom, -float.Sin(yaw) * along);
            _renderer.Draw(mesh, _solid, center + offset, scale, sunk ? Palette.Wreck : color, yaw);
        }

        Part(_hulls[ship.Length], 0, 0, new float3(1, 0.30f, 1), Palette.Hull);
        Part(_hulls[ship.Length], 0, 0.30f, new float3(0.93f, 0.02f, 0.86f), Palette.Deck);

        void Tower(float along, float length)
        {
            Part(_box, along, 0.32f, new float3(length, 0.18f, 0.36f), Palette.Tower);
            Part(_box, along + length * 0.1f, 0.50f, new float3(length * 0.6f, 0.14f, 0.26f), Palette.Tower);
        }

        void Funnel(float along) => Part(_cylinder, along, 0.32f, new float3(0.17f, 0.42f, 0.17f), Palette.Funnel);

        void Gun(float along, float direction)
        {
            Part(_cylinder, along, 0.32f, new float3(0.32f, 0.13f, 0.32f), Palette.Tower);
            Part(_box, along + direction * 0.24f, 0.37f, new float3(0.36f, 0.05f, 0.05f), Palette.Hull);
        }

        switch (ship.Length)
        {
            case 1:
                Tower(-0.08f, 0.28f);
                break;
            case 2:
                Tower(0.05f, 0.45f);
                Funnel(-0.38f);
                break;
            case 3:
                Gun(0.72f, 1);
                Tower(0.10f, 0.55f);
                Funnel(-0.38f);
                Gun(-0.80f, -1);
                break;
            default:
                Gun(1.20f, 1);
                Gun(0.72f, 1);
                Tower(0.10f, 0.70f);
                Funnel(-0.42f);
                Funnel(-0.68f);
                Gun(-1.20f, -1);
                break;
        }
    }

    public void DrawShot(Side side, Coordinate cell, bool hit)
    {
        var center = Center(side, cell);
        if (hit)
        {
            // Flames flicker, each cell in its own rhythm.
            var flicker = 1 + 0.12f * float.Sin(_renderer.Seconds * 9 + cell.Column * 2.1f + cell.Row * 3.7f);
            _renderer.Draw(_cone, _solid, center + new float3(0, 0.12f, 0),
                new float3(0.56f, 0.70f * flicker, 0.56f), Palette.Flame);
            _renderer.Draw(_cone, _solid, center + new float3(0.10f, 0.12f, 0.14f),
                new float3(0.30f, 0.52f / flicker, 0.30f), Palette.FlameCore);
        }
        else
        {
            _renderer.Draw(_cylinder, _solid, center + new float3(0, BoardHeight, 0),
                new float3(0.34f, 0.06f, 0.34f), Palette.Splash);
        }
    }

    public void DrawHighlight(Side side, Coordinate cell, float4 color) =>
        _seeThrough.Add((Center(side, cell) + new float3(0, BoardHeight + 0.03f, 0), new float3(0.94f, 1, 0.94f), color));

    /// <summary>A shell flying in an arc towards a cell on the given side.</summary>
    public void DrawShell(Side side, Coordinate cell, float progress)
    {
        var from = new float3(-BoardX(side), 0.5f, 0);
        var position = from + (Center(side, cell) - from) * progress;
        position.Y = 0.2f + 4.5f * 4 * progress * (1 - progress) + 0.3f * (1 - progress);
        _renderer.Draw(_cylinder, _solid, position, new float3(0.24f, 0.24f, 0.24f), Palette.Shell);
    }

    public void DrawLabels(Side side)
    {
        for (var i = 0; i < GameRules.BoardSize; i++)
        {
            Hud.Label(PointerAt(side, new Coordinate(i, -1)), ((char)('A' + i)).ToString());
            Hud.Label(PointerAt(side, new Coordinate(-1, i)), (i + 1).ToString());
        }
    }

    public void DrawCaption(Side side, string text) =>
        Hud.Label(_camera.PointInWindow(new float3(BoardX(side), 0, Half + 0.9f)), text);

    private static float BoardX(Side side) => side == Side.Player ? -BoardOffset : BoardOffset;

    private static float3 Center(Side side, Coordinate cell) =>
        new(BoardX(side) - Half + cell.Column + 0.5f, 0, cell.Row - Half + 0.5f);

    private static Vertex[] Hull(int length)
    {
        var end = length / 2f - 0.12f;
        const float side = 0.32f;
        return Shapes.Prism(
            [
                new(-end, -side * 0.7f), new(-end, side * 0.7f), new(-end + 0.18f, side),
                new(end - 0.42f, side), new(end - 0.14f, side * 0.5f), new(end, 0),
                new(end - 0.14f, -side * 0.5f), new(end - 0.42f, -side), new(-end + 0.18f, -side),
            ],
            bottomTaper: 0.88f
        );
    }

    private void Box(float3 position, float3 scale, float4 color) =>
        _renderer.Draw(_box, _solid, position, scale, color);
}
