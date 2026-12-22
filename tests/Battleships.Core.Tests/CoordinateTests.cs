using Battleships.Core;
using Xunit;

namespace Battleships.Core.Tests;

public class CoordinateTests
{
    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(9, 9, true)]
    [InlineData(10, 0, false)]
    [InlineData(0, 10, false)]
    [InlineData(-1, 0, false)]
    [InlineData(0, -1, false)]
    public void IsInside_ChecksBothAxes(int column, int row, bool expected) =>
        Assert.Equal(expected, new Coordinate(column, row).IsInside(10));
}
