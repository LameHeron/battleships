using Xunit;

namespace Battleships.Core.Tests;

public class PlayerBoardTests
{
    private static Ship Horizontal(int column, int row, int length) =>
        new(new Coordinate(column, row), length, Orientation.Horizontal);

    [Theory]
    [InlineData(0, 1)] // Side by side.
    [InlineData(4, 1)] // Corner to corner.
    [InlineData(3, 0)] // Overlapping.
    [InlineData(8, 5)] // Off the edge.
    public void CanPlace_RejectsTouchingOverlappingAndOutside(int column, int row)
    {
        var board = new PlayerBoard();
        board.Place(Horizontal(0, 0, 4));

        Assert.False(board.CanPlace(Horizontal(column, row, 3)));
        Assert.True(board.CanPlace(Horizontal(5, 0, 3)));
    }

    [Fact]
    public void CanPlace_RejectsMoreShipsThanTheFleetHas()
    {
        var board = new PlayerBoard();
        board.Place(Horizontal(0, 0, 4));

        Assert.False(board.CanPlace(Horizontal(0, 5, 4)));
    }

    [Fact]
    public void ReceiveShot_ReportsMissHitAndSunk()
    {
        var board = PlayerBoard.CreateRandom(new Random(1));
        var ship = board.Ships.First(s => s.Length == 2);
        var cells = ship.Cells().ToArray();
        var water = cells[0].Neighbours(GameRules.BoardSize).First(cell => !cells.Contains(cell));

        Assert.Equal(ShotResult.Miss, board.ReceiveShot(water));
        Assert.Equal(ShotResult.Hit, board.ReceiveShot(cells[0]));
        Assert.Equal(ShotResult.Sunk, board.ReceiveShot(cells[1]));
        Assert.Throws<InvalidOperationException>(() => board.ReceiveShot(cells[0]));
        Assert.Throws<ArgumentOutOfRangeException>(() => board.ReceiveShot(new Coordinate(10, 0)));
    }

    [Fact]
    public void CreateRandom_AlwaysPlacesAFullFleetThatDoesNotTouch()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var board = PlayerBoard.CreateRandom(new Random(seed));

            Assert.Equal(GameRules.Fleet, board.Ships.Select(ship => ship.Length));
            foreach (var ship in board.Ships)
            {
                var around = ship.Cells().SelectMany(cell => cell.Neighbours(GameRules.BoardSize));
                Assert.All(around, cell => Assert.True(board.ShipAt(cell) is null || board.ShipAt(cell) == ship));
            }
        }
    }
}
