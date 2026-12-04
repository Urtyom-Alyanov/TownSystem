using TownSystem.FireService.Models;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;

namespace TownSystem.FireService.Tests;

public sealed class FireStationTests
{
    [Fact]
    public void Constructor_SetsProperties()
    {
        var id = EntityId.New();

        var station = new FireStation(
            "Главная станция",
            new Position(4, 8),
            new Footprint(3, 2),
            capacity: 25,
            floors: 2,
            wear: 0.4,
            id: id);

        Assert.Equal(id, station.Id);
        Assert.Equal("Главная станция", station.Name);
        Assert.Equal(new Position(4, 8), station.Position);
        Assert.Equal(new Footprint(3, 2), station.Footprint);
        Assert.Equal(25u, station.Capacity);
        Assert.Equal(2u, station.Floors);
        Assert.Equal(0.4, station.Wear);
        Assert.Equal(BuildingCategory.Emergency, station.Category);
        Assert.True(station.IsOperational);
    }

    [Fact]
    public void Constructor_Defaults_AreNewStation()
    {
        var station = CreateStation();

        Assert.Equal(1u, station.Floors);
        Assert.Equal(0, station.Wear);
        Assert.NotEqual(Guid.Empty, station.Id.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_InvalidName_Throws(string? name)
    {
        Assert.Throws<ArgumentException>(() =>
            new FireStation(
                name!,
                new Position(0, 0),
                new Footprint(1, 1),
                capacity: 1));
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    [InlineData(double.NaN, 0)]
    [InlineData(0, double.NaN)]
    [InlineData(double.PositiveInfinity, 0)]
    [InlineData(0, double.NegativeInfinity)]
    public void Constructor_InvalidPosition_Throws(double x, double y)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FireStation(
                "Станция",
                new Position(x, y),
                new Footprint(1, 1),
                capacity: 1));
    }

    [Theory]
    [InlineData(0u, 2u)]
    [InlineData(2u, 0u)]
    public void Constructor_ZeroFootprint_Throws(uint width, uint height)
    {
        Assert.Throws<ArgumentException>(() =>
            new FireStation(
                "Станция",
                new Position(0, 0),
                new Footprint(width, height),
                capacity: 1));
    }

    [Fact]
    public void Constructor_ZeroCapacity_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FireStation(
                "Станция",
                new Position(0, 0),
                new Footprint(1, 1),
                capacity: 0));
    }

    [Fact]
    public void Constructor_ZeroFloors_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FireStation(
                "Станция",
                new Position(0, 0),
                new Footprint(1, 1),
                capacity: 1,
                floors: 0));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(1.1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Constructor_InvalidWear_Throws(double wear)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new FireStation(
                "Станция",
                new Position(0, 0),
                new Footprint(1, 1),
                capacity: 1,
                wear: wear));
    }

    [Fact]
    public void ApplyDamage_IncreasesWear_UpToOne()
    {
        var station = CreateStation(wear: 0.5);

        station.ApplyDamage(0.5);

        Assert.Equal(1, station.Wear);
        Assert.False(station.IsOperational);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ApplyDamage_InvalidAmount_Throws(double amount)
    {
        var station = CreateStation();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => station.ApplyDamage(amount));

        Assert.Equal(0, station.Wear);
    }

    [Fact]
    public void Repair_ReducesWear_ToZero()
    {
        var station = CreateStation(wear: 0.5);

        station.Repair(1);

        Assert.Equal(0, station.Wear);
        Assert.True(station.IsOperational);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Repair_InvalidAmount_Throws(double amount)
    {
        var station = CreateStation(wear: 0.5);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => station.Repair(amount));

        Assert.Equal(0.5, station.Wear);
    }

    private static FireStation CreateStation(
        double wear = 0,
        uint capacity = 10) =>
        new(
            "Пожарная станция",
            new Position(1, 1),
            new Footprint(2, 2),
            capacity,
            wear: wear);
}
