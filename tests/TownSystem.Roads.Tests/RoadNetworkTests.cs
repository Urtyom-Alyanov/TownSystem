using TownSystem.Roads.Models;
using TownSystem.Roads.Services;
using TownSystem.SharedLib.Contracts;
using TownSystem.SharedLib.Core;

namespace TownSystem.Roads.Tests;

public sealed class RoadNetworkTests
{
    private sealed class StubMapService : IMapService
    {
        private readonly Dictionary<(uint, uint), TerrainType> _terrains = [];
        private readonly HashSet<(uint, uint)> _occupied = [];

        public uint Width { get; init; } = 20;
        public uint Height { get; init; } = 20;

        public void SetTerrain(uint x, uint y, TerrainType terrain) => _terrains[(x, y)] = terrain;

        public bool IsOccupied(uint x, uint y) => _occupied.Contains((x, y));

        public bool InBounds(uint x, uint y) => x < Width && y < Height;

        public TerrainType GetTerrain(uint x, uint y) => _terrains.GetValueOrDefault((x, y), TerrainType.Plain);

        public bool IsBuildable(uint x, uint y) => InBounds(x, y) && !_occupied.Contains((x, y)) && GetTerrain(x, y) != TerrainType.Water;

        public ResourceDeposit? GetDeposit(uint x, uint y) => null;

        public double Extract(uint x, uint y, double amount) => 0;

        public bool CanPlaceArea(uint x, uint y, uint width, uint height, PlacementKind kind)
        {
            if (width == 0 || height == 0 || x + width > Width || y + height > Height)
            {
                return false;
            }

            for (uint cx = x; cx < x + width; cx++)
            {
                for (uint cy = y; cy < y + height; cy++)
                {
                    if (_occupied.Contains((cx, cy)))
                    {
                        return false;
                    }

                    TerrainType terrain = GetTerrain(cx, cy);
                    if (kind == PlacementKind.WaterInfrastructure && terrain != TerrainType.Water)
                    {
                        return false;
                    }

                    if (kind != PlacementKind.WaterInfrastructure && terrain == TerrainType.Water)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public bool TryOccupyArea(uint x, uint y, uint width, uint height, PlacementKind kind)
        {
            if (!CanPlaceArea(x, y, width, height, kind))
            {
                return false;
            }

            for (uint cx = x; cx < x + width; cx++)
            {
                for (uint cy = y; cy < y + height; cy++)
                {
                    _occupied.Add((cx, cy));
                }
            }

            return true;
        }

        public void ReleaseArea(uint x, uint y, uint width, uint height)
        {
            for (uint cx = x; cx < x + width; cx++)
            {
                for (uint cy = y; cy < y + height; cy++)
                {
                    _occupied.Remove((cx, cy));
                }
            }
        }
    }

    [Fact]
    public void TryBuildAndRemoveRoad_OccupiesAndReleasesMapCells()
    {
        StubMapService map = new();
        RoadNetwork network = new();
        network.AttachMap(map);

        Assert.True(network.TryBuildRoad(2, 3, RoadType.AsphaltRoad));
        Assert.True(map.IsOccupied(2, 3));
        Assert.True(network.HasRoad(2, 3));
        Assert.Equal(1, network.RoadCount);

        // Обновление типа существующей дороги
        Assert.True(network.TryBuildRoad(2, 3, RoadType.Highway));
        Assert.Equal(RoadType.Highway, network.GetRoad(2, 3)?.Type);

        // Удаление освобождает клетку на карте
        Assert.True(network.RemoveRoad(2, 3));
        Assert.False(map.IsOccupied(2, 3));
        Assert.False(network.HasRoad(2, 3));
        Assert.False(network.RemoveRoad(2, 3));
    }

    [Fact]
    public void TryBuildRoad_BridgeAllowedOnWater_AsphaltRejectedOnWater()
    {
        StubMapService map = new();
        map.SetTerrain(4, 4, TerrainType.Water);

        RoadNetwork network = new();
        network.AttachMap(map);

        Assert.False(network.TryBuildRoad(4, 4, RoadType.AsphaltRoad));
        Assert.True(network.TryBuildRoad(4, 4, RoadType.Bridge));
        Assert.True(map.IsOccupied(4, 4));
    }

    [Fact]
    public void BuildLine_CreatesConnectedLShapedRoad()
    {
        RoadNetwork network = new();
        int built = network.BuildLine(1, 1, 4, 3, RoadType.AsphaltRoad);

        Assert.Equal(6, built);
        Route? route = network.FindRoute(new Position(1, 1), new Position(4, 3), TransportMode.Car);
        Assert.NotNull(route);
        Assert.Equal(6, route.Points.Count);
        Assert.Equal(5.0, route.Length, 5);
    }

    [Fact]
    public void FindRoute_RespectsTransportModeAndRoadTypes()
    {
        RoadNetwork network = new();
        network.BuildLine(0, 0, 4, 0, RoadType.Footpath);

        Assert.NotNull(network.FindRoute(new Position(0, 0), new Position(4, 0), TransportMode.Pedestrian));
        Assert.NotNull(network.FindRoute(new Position(0, 0), new Position(4, 0), TransportMode.Bicycle));
        Assert.Null(network.FindRoute(new Position(0, 0), new Position(4, 0), TransportMode.Car));

        network.BuildLine(0, 2, 4, 2, RoadType.RailTrack);
        Assert.NotNull(network.FindRoute(new Position(0, 2), new Position(4, 2), TransportMode.Rail));
        Assert.Null(network.FindRoute(new Position(0, 2), new Position(4, 2), TransportMode.Car));
    }

    [Fact]
    public void FindRoute_DetoursAroundBlockedCell()
    {
        RoadNetwork network = new();
        // Прямой путь (0,0) -> (2,0) и объезд через y=1
        network.BuildLine(0, 0, 2, 0, RoadType.AsphaltRoad);
        network.BuildLine(0, 1, 2, 1, RoadType.AsphaltRoad);

        Assert.True(network.SetBlocked(1, 0, true));

        Route? route = network.FindRoute(new Position(0, 0), new Position(2, 0), TransportMode.Car);
        Assert.NotNull(route);
        Assert.DoesNotContain(route.Points, p => p == new Position(1.5, 0.5));
        Assert.Equal(4.0, route.Length, 5);
    }

    [Fact]
    public void FindRoute_PrefersFasterHighwayOverSlowerDirtRoad()
    {
        RoadNetwork network = new();
        // Верхний путь — грунтовка (длина 4, стоимость 4 / 0.65 ≈ 6.15)
        network.TryBuildRoad(0, 0, RoadType.AsphaltRoad);
        network.TryBuildRoad(1, 0, RoadType.DirtRoad);
        network.TryBuildRoad(2, 0, RoadType.DirtRoad);
        network.TryBuildRoad(3, 0, RoadType.DirtRoad);
        network.TryBuildRoad(4, 0, RoadType.AsphaltRoad);

        // Нижний путь — магистраль (длина 6, стоимость 2/1.6 + ... < 6.15)
        network.TryBuildRoad(0, 1, RoadType.Highway);
        network.TryBuildRoad(1, 1, RoadType.Highway);
        network.TryBuildRoad(2, 1, RoadType.Highway);
        network.TryBuildRoad(3, 1, RoadType.Highway);
        network.TryBuildRoad(4, 1, RoadType.Highway);

        Route? route = network.FindRoute(new Position(0, 0), new Position(4, 0), TransportMode.Car);
        Assert.NotNull(route);
        Assert.Contains(route.Points, p => p == new Position(2.5, 1.5));
    }

    [Fact]
    public void FindRoute_AirAndShipModesWorkWithMap()
    {
        StubMapService map = new();
        map.SetTerrain(1, 1, TerrainType.Water);
        map.SetTerrain(2, 1, TerrainType.Water);
        map.SetTerrain(3, 1, TerrainType.Water);

        RoadNetwork network = new();
        network.AttachMap(map);

        Route? air = network.FindRoute(new Position(0, 0), new Position(3, 4), TransportMode.Air);
        Assert.NotNull(air);
        Assert.Equal(5.0, air.Length, 5);

        Route? ship = network.FindRoute(new Position(1, 1), new Position(3, 1), TransportMode.Ship);
        Assert.NotNull(ship);
        Assert.Equal(2.0, ship.Length, 5);

        // Корабль не может плыть по суше
        Assert.Null(network.FindRoute(new Position(0, 0), new Position(3, 1), TransportMode.Ship));
    }

    [Fact]
    public void FindRoute_SameCellAndOutOfBoundsHandled()
    {
        StubMapService map = new() { Width = 5, Height = 5 };
        RoadNetwork network = new();
        network.AttachMap(map);
        network.TryBuildRoad(1, 1, RoadType.AsphaltRoad);

        Route? same = network.FindRoute(new Position(1.2, 1.8), new Position(1.9, 1.1), TransportMode.Car);
        Assert.NotNull(same);
        Assert.Single(same.Points);
        Assert.Equal(0, same.Length);

        Assert.Null(network.FindRoute(new Position(-1, 0), new Position(1, 1), TransportMode.Car));
        Assert.Null(network.FindRoute(new Position(1, 1), new Position(10, 10), TransportMode.Air));
    }
}