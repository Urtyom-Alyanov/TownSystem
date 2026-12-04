using TownSystem.FireService.Development;
using TownSystem.FireService.Models;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Events;
using TownSystem.SharedLib.Simulation;

namespace TownSystem.FireService.Tests;

public sealed class TemporaryBuildingRegistryTests
{
    [Fact]
    public void Constructor_NullEventBus_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new TemporaryBuildingRegistry(null!));
    }

    [Fact]
    public void TryAdd_Null_Throws()
    {
        var registry = CreateRegistry(out _);

        Assert.Throws<ArgumentNullException>(
            () => registry.TryAdd(null!));
    }

    [Fact]
    public void TryAdd_NewBuilding_PublishesBuildingAdded()
    {
        var registry = CreateRegistry(out var events);
        var added = new List<BuildingAdded>();
        events.Subscribe<BuildingAdded>(added.Add);

        var station = CreateStation();

        Assert.True(registry.TryAdd(station));

        Assert.Same(station, Assert.Single(registry.All));
        Assert.Same(station, registry.Find(station.Id));

        var published = Assert.Single(added);
        Assert.Equal(station.Id, published.BuildingId);
    }

    [Fact]
    public void TryAdd_Duplicate_ReturnsFalse()
    {
        var registry = CreateRegistry(out _);
        var station = CreateStation();

        Assert.True(registry.TryAdd(station));
        Assert.False(registry.TryAdd(station));
        Assert.Single(registry.All);
    }

    [Fact]
    public void Remove_Unknown_ReturnsFalse()
    {
        var registry = CreateRegistry(out _);

        Assert.False(registry.Remove(EntityId.New()));
    }

    [Fact]
    public void Remove_Existing_PublishesBuildingRemoved()
    {
        var registry = CreateRegistry(out var events);
        var removed = new List<BuildingRemoved>();
        events.Subscribe<BuildingRemoved>(removed.Add);

        var station = CreateStation();
        Assert.True(registry.TryAdd(station));

        Assert.True(registry.Remove(station.Id));

        Assert.Empty(registry.All);
        Assert.Null(registry.Find(station.Id));

        var published = Assert.Single(removed);
        Assert.Equal(station.Id, published.BuildingId);
    }

    [Fact]
    public void Find_ReturnsNullForUnknown()
    {
        var registry = CreateRegistry(out _);

        Assert.Null(registry.Find(EntityId.New()));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void FindNear_InvalidRadius_Throws(double radius)
    {
        var registry = CreateRegistry(out _);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            registry.FindNear(new Position(0, 0), radius));
    }

    [Fact]
    public void FindNear_FiltersByDistance()
    {
        var registry = CreateRegistry(out _);

        var near = CreateStation("Близко", new Position(3, 4));
        var far = CreateStation("Далеко", new Position(10, 10));

        Assert.True(registry.TryAdd(near));
        Assert.True(registry.TryAdd(far));

        var found = registry.FindNear(new Position(0, 0), 5)
            .ToArray();

        var single = Assert.Single(found);
        Assert.Same(near, single);
    }

    [Fact]
    public void Module_Metadata()
    {
        var module = new TemporaryBuildingRegistryModule();

        Assert.Equal("Temporary Building Registry", module.Name);
        Assert.Equal(-50, module.Order);
    }

    [Fact]
    public void Module_Initialize_NullWorld_Throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new TemporaryBuildingRegistryModule()
                .Initialize(null!));
    }

    [Fact]
    public void Module_Initialize_RegistersService()
    {
        var world = new World();

        world.RegisterModule(new TemporaryBuildingRegistryModule());

        var registry =
            world.GetService<IBuildingRegistry>();

        var station = CreateStation();
        Assert.True(registry.TryAdd(station));
        Assert.Same(station, registry.Find(station.Id));
    }

    [Fact]
    public void Module_Tick_DoesNothing()
    {
        var world = new World();
        var module = new TemporaryBuildingRegistryModule();

        world.RegisterModule(module);
        world.Start();

        module.Tick(new TickContext(
            TimeSpan.FromSeconds(1),
            world.Clock.Now));
    }

    private static TemporaryBuildingRegistry CreateRegistry(
        out EventBus events)
    {
        events = new EventBus();
        return new TemporaryBuildingRegistry(events);
    }

    private static FireStation CreateStation(
        string name = "Пожарная станция",
        Position? position = null) =>
        new(
            name,
            position ?? new Position(0, 0),
            new Footprint(2, 2),
            capacity: 10);
}
