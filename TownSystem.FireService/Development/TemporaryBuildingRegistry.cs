
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;
using TownSystem.SharedLib.Events;
using TownSystem.SharedLib.Simulation;

namespace TownSystem.FireService.Development;

/// <summary>
/// Временная заглушка общего реестра зданий.
/// Удалить после подключения полноценной реализации.
/// </summary>
public sealed class TemporaryBuildingRegistry : IBuildingRegistry
{
    private readonly IEventBus _events;
    private readonly Dictionary<EntityId, IBuilding> _buildings = new();

    public TemporaryBuildingRegistry(IEventBus events)
    {
        _events = events ?? throw new ArgumentNullException(nameof(events));
    }

    public IReadOnlyCollection<IBuilding> All =>
        _buildings.Values.ToArray();

    public bool TryAdd(IBuilding building)
    {
        ArgumentNullException.ThrowIfNull(building);

        if (!_buildings.TryAdd(building.Id, building))
            return false;

        _events.Publish(new BuildingAdded(building.Id));
        return true;
    }

    public bool Remove(EntityId id)
    {
        if (!_buildings.Remove(id))
            return false;

        _events.Publish(new BuildingRemoved(id));
        return true;
    }

    public IBuilding? Find(EntityId id) =>
        _buildings.GetValueOrDefault(id);

    public IEnumerable<IBuilding> FindNear(Position center, double radius)
    {
        if (!double.IsFinite(radius) || radius < 0)
            throw new ArgumentOutOfRangeException(nameof(radius));

        return _buildings.Values
            .Where(building =>
                building.Position.DistanceTo(center) <= radius)
            .ToArray();
    }
}
/// Временно регистрирует заглушку реестра зданий в мире.
/// Удалить после подключения основной реализации.
/// </summary>
public sealed class TemporaryBuildingRegistryModule : ISimulationModule
{
    public string Name => "Temporary Building Registry";

    public int Order => -50;

    public void Initialize(IWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        world.RegisterService<IBuildingRegistry>(
            new TemporaryBuildingRegistry(world.Events));
    }

    public void Tick(TickContext context)
    {
    }
}