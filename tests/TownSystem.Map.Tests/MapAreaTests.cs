using TownSystem.Map.Models;
using TownSystem.Map.Services;
using TownSystem.Map.Terrains;
using TownSystem.SharedLib.Contracts;

namespace TownSystem.Map.Tests;

/// <summary>
/// Проверяем занятие и освобождение участков через общий сервис карты
/// </summary>
public class MapAreaTests
{
    // Занятый участок блокирует застройку, а после освобождения клетки снова свободны
    [Test]
    public void OccupyAndReleaseAreaChangesBuildability()
    {
        IMapService service = new MapService(new Models.Map(4, 4));

        Assert.That(service.CanPlaceArea(1, 1, 2, 2, PlacementKind.Building), Is.True);
        Assert.That(service.TryOccupyArea(1, 1, 2, 2, PlacementKind.Building), Is.True);
        Assert.That(service.IsBuildable(2, 2), Is.False);
        Assert.That(service.CanPlaceArea(2, 2, 1, 1, PlacementKind.Building), Is.False);
        Assert.That(service.TryOccupyArea(0, 0, 2, 2, PlacementKind.Building), Is.False);
        Assert.That(service.IsBuildable(0, 0), Is.True);

        service.ReleaseArea(1, 1, 2, 2);

        Assert.That(service.IsBuildable(2, 2), Is.True);
        Assert.That(service.TryOccupyArea(1, 1, 2, 2, PlacementKind.Building), Is.True);
    }

    // Участок вне карты или нулевого размера никогда не подходит и не вызывает переполнения
    [Test]
    public void AreasOutsideMapAreRejected()
    {
        IMapService service = new MapService(new Models.Map(3, 3));

        Assert.That(service.CanPlaceArea(2, 2, 2, 1, PlacementKind.Building), Is.False);
        Assert.That(service.TryOccupyArea(0, 0, 4, 1, PlacementKind.Building), Is.False);
        Assert.That(service.CanPlaceArea(0, 0, 0, 1, PlacementKind.Building), Is.False);
        Assert.That(service.CanPlaceArea(uint.MaxValue, 0, 1, 1, PlacementKind.Building), Is.False);
        Assert.That(service.TryOccupyArea(1, 1, uint.MaxValue, 1, PlacementKind.Building), Is.False);
        Assert.That(service.IsBuildable(0, 0), Is.True);
        Assert.Throws<ArgumentOutOfRangeException>(() => service.ReleaseArea(2, 2, 2, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => service.ReleaseArea(0, 0, 0, 1));
    }

    // Дорога занимает клетки как наземная инфраструктура, поэтому здание поверх неё не встанет
    [Test]
    public void RoadBlocksBuildingsButNotOnWater()
    {
        Models.Map map = new Models.Map(3, 1);
        map.SetCell(new MapCell(new Coordinates(2, 0), new WaterBody(), new Relief(-5)));
        IMapService service = new MapService(map);

        Assert.That(service.TryOccupyArea(0, 0, 2, 1, PlacementKind.LandInfrastructure), Is.True);
        Assert.That(service.CanPlaceArea(1, 0, 1, 1, PlacementKind.Building), Is.False);
        Assert.That(service.CanPlaceArea(2, 0, 1, 1, PlacementKind.LandInfrastructure), Is.False);
        Assert.That(service.CanPlaceArea(2, 0, 1, 1, PlacementKind.WaterInfrastructure), Is.True);
    }
}
