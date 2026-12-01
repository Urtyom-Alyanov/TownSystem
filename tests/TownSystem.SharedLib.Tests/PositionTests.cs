using TownSystem.SharedLib.Core;

namespace TownSystem.SharedLib.Tests;

public class PositionTests
{
    [Fact]
    public void TryToCell_floors_fractional_positions()
    {
        Assert.True(new Position(3.9, 0.2).TryToCell(out var x, out var y));
        Assert.Equal(3u, x);
        Assert.Equal(0u, y);
    }

    [Theory]
    [InlineData(-0.5, 1)]
    [InlineData(1, -3)]
    [InlineData(double.NaN, 0)]
    [InlineData(double.PositiveInfinity, 0)]
    [InlineData(5e9, 0)]
    public void TryToCell_rejects_positions_that_are_not_cells(double px, double py)
    {
        Assert.False(new Position(px, py).TryToCell(out _, out _));
    }
}
